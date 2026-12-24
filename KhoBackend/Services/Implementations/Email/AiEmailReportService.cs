using System.Globalization;
using System.Net.Mail;
using System.Text;
using System.Text.RegularExpressions;
using KhoBackend.Data;
using KhoBackend.DTOs.Common;
using KhoBackend.DTOs.Reports;
using KhoBackend.Helpers;
using KhoBackend.Models;
using KhoBackend.Services.Implementations.Copilot;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations.Email
{
    public partial class AiEmailReportService : IAiEmailReportService
    {
        public const string DistributedLockResource = "KhoXR_EmailReport_Lock";

        private readonly AppDbContext _context;
        private readonly IEmailSenderService _emailSender;
        private readonly ILlmGatewayService _llmGateway;
        private readonly IAuditLogService _auditLogService;
        private readonly IDataProtectionProvider? _dataProtectionProvider;
        private readonly ILogger<AiEmailReportService> _logger;

        [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled)]
        private static partial Regex StrictEmailRegex();

        public AiEmailReportService(
            AppDbContext context,
            IEmailSenderService emailSender,
            ILlmGatewayService llmGateway,
            IAuditLogService auditLogService,
            ILogger<AiEmailReportService> logger,
            IDataProtectionProvider? dataProtectionProvider = null)
        {
            _context = context;
            _emailSender = emailSender;
            _llmGateway = llmGateway;
            _auditLogService = auditLogService;
            _logger = logger;
            _dataProtectionProvider = dataProtectionProvider;
        }

        public async Task<EmailReportConfigDto> GetConfigAsync(
            bool isAdmin,
            CancellationToken cancellationToken = default)
        {
            var cfg = await GetOrCreateConfigAsNoTrackingAsync(cancellationToken);
            return MapToDto(cfg, isAdmin);
        }

        public async Task<ServiceResult<EmailReportConfigDto>> UpdateConfigAsync(
            UpdateEmailReportConfigRequestDto request,
            string actorEmail,
            string actorName,
            bool isAdmin,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
            {
                return ServiceResult<EmailReportConfigDto>.Fail(400, "Dữ liệu cấu hình không hợp lệ.");
            }

            var cfg = await GetOrCreateTrackedConfigAsync(cancellationToken);

            // RBAC: Only Admin may alter SMTP credentials or App Password
            if (!isAdmin)
            {
                var touchesSmtpCredentials =
                    !string.IsNullOrWhiteSpace(request.AppPassword) ||
                    (request.SmtpHost != null && !string.Equals(request.SmtpHost.Trim(), cfg.SmtpHost, StringComparison.OrdinalIgnoreCase)) ||
                    (request.SmtpPort.HasValue && request.SmtpPort.Value != cfg.SmtpPort) ||
                    (request.UseSsl.HasValue && request.UseSsl.Value != cfg.UseSsl) ||
                    (request.SenderEmail != null && !string.Equals(request.SenderEmail.Trim(), cfg.SenderEmail, StringComparison.OrdinalIgnoreCase)) ||
                    (request.SenderName != null && !string.Equals(request.SenderName.Trim(), cfg.SenderName, StringComparison.Ordinal));

                if (touchesSmtpCredentials)
                {
                    return ServiceResult<EmailReportConfigDto>.Fail(
                        403,
                        "Chỉ Quản trị viên (Admin) mới có quyền thay đổi thông tin Gmail SMTP hoặc App Password.");
                }
            }

            var nextHost = request.SmtpHost != null ? request.SmtpHost.Trim() : cfg.SmtpHost;
            if (string.IsNullOrWhiteSpace(nextHost) || nextHost.Length > 128 || !SmtpEmailSenderService.IsSafeExternalSmtpHost(nextHost))
            {
                return ServiceResult<EmailReportConfigDto>.Fail(400, "Máy chủ SMTP Host không hợp lệ hoặc trỏ tới địa chỉ nội bộ.");
            }

            var nextPort = request.SmtpPort ?? cfg.SmtpPort;
            if (nextPort < 1 || nextPort > 65535)
            {
                return ServiceResult<EmailReportConfigDto>.Fail(400, "Cổng SMTP phải nằm trong khoảng 1 đến 65535.");
            }

            var nextUseSsl = request.UseSsl ?? cfg.UseSsl;
            if (!nextUseSsl)
            {
                return ServiceResult<EmailReportConfigDto>.Fail(400, "Bắt buộc bật mã hóa TLS/SSL cho kết nối SMTP.");
            }
            var nextSenderName = request.SenderName != null
                ? (string.IsNullOrWhiteSpace(request.SenderName) ? "KhoXR Báo Cáo Tự Động" : request.SenderName.Trim())
                : cfg.SenderName;
            if (nextSenderName.Length > 128)
            {
                return ServiceResult<EmailReportConfigDto>.Fail(400, "Tên người gửi không được vượt quá 128 ký tự.");
            }

            var nextSenderEmail = request.SenderEmail != null ? request.SenderEmail.Trim() : cfg.SenderEmail;
            if (!string.IsNullOrWhiteSpace(nextSenderEmail) && !IsValidSingleEmail(nextSenderEmail))
            {
                return ServiceResult<EmailReportConfigDto>.Fail(400, $"Email gửi '{nextSenderEmail}' không đúng định dạng.");
            }
            if (nextSenderEmail.Length > 256)
            {
                return ServiceResult<EmailReportConfigDto>.Fail(400, "Email gửi không được vượt quá 256 ký tự.");
            }

            var rawRecipients = request.RecipientEmails ?? cfg.RecipientEmails;
            if (!TryParseEmailList(rawRecipients, out var parsedRecipients, out var invalidRecipient))
            {
                return ServiceResult<EmailReportConfigDto>.Fail(
                    400,
                    $"Email nhận '{invalidRecipient}' không đúng định dạng.");
            }
            var normalizedRecipients = string.Join(", ", parsedRecipients);
            if (normalizedRecipients.Length > 1000)
            {
                return ServiceResult<EmailReportConfigDto>.Fail(400, "Danh sách email nhận vượt quá giới hạn 1000 ký tự.");
            }

            var nextFrequency = NormalizeFrequency(request.ScheduleFrequency ?? cfg.ScheduleFrequency);
            if (nextFrequency == null)
            {
                return ServiceResult<EmailReportConfigDto>.Fail(400, "Tần suất gửi chỉ hỗ trợ 'Daily' (Hàng ngày) hoặc 'Weekly' (Hàng tuần).");
            }

            var nextHour = request.SendHourLocal ?? cfg.SendHourLocal;
            var nextMinute = request.SendMinuteLocal ?? cfg.SendMinuteLocal;
            if (nextHour < 0 || nextHour > 23 || nextMinute < 0 || nextMinute > 59)
            {
                return ServiceResult<EmailReportConfigDto>.Fail(400, "Giờ gửi báo cáo không hợp lệ (00:00 – 23:59).");
            }

            var nextTimeZoneId = string.IsNullOrWhiteSpace(request.TimeZoneId)
                ? cfg.TimeZoneId
                : request.TimeZoneId.Trim();
            if (nextTimeZoneId.Length > 64)
            {
                return ServiceResult<EmailReportConfigDto>.Fail(400, "TimeZoneId không hợp lệ.");
            }

            var nextEncryptedPassword = cfg.EncryptedAppPassword;
            if (!string.IsNullOrWhiteSpace(request.AppPassword))
            {
                var cleanedPass = EmailAppPasswordProtector.NormalizeRawPassword(request.AppPassword);
                if (cleanedPass.Length < 6)
                {
                    return ServiceResult<EmailReportConfigDto>.Fail(400, "App Password Gmail phải có ít nhất 6 ký tự (thường 16 ký tự).");
                }
                nextEncryptedPassword = EmailAppPasswordProtector.Protect(_dataProtectionProvider, cleanedPass);
            }
            else if (!string.IsNullOrWhiteSpace(cfg.EncryptedAppPassword) &&
                     !EmailAppPasswordProtector.IsProtected(cfg.EncryptedAppPassword))
            {
                nextEncryptedPassword = EmailAppPasswordProtector.Protect(_dataProtectionProvider, cfg.EncryptedAppPassword);
            }

            var nextEnabled = request.IsEnabled ?? cfg.IsEnabled;
            var nextIncludeAi = request.IncludeAiExecutiveSummary ?? cfg.IncludeAiExecutiveSummary;

            if (nextEnabled)
            {
                if (string.IsNullOrWhiteSpace(nextSenderEmail))
                {
                    return ServiceResult<EmailReportConfigDto>.Fail(400, "Vui lòng nhập Gmail người gửi trước khi bật báo cáo tự động.");
                }
                if (string.IsNullOrWhiteSpace(nextEncryptedPassword))
                {
                    return ServiceResult<EmailReportConfigDto>.Fail(400, "Vui lòng nhập App Password Gmail trước khi bật báo cáo tự động.");
                }
                if (parsedRecipients.Count == 0)
                {
                    return ServiceResult<EmailReportConfigDto>.Fail(400, "Vui lòng nhập ít nhất 1 email nhận báo cáo trước khi bật gửi tự động.");
                }
            }

            cfg.IsEnabled = nextEnabled;
            cfg.SmtpHost = nextHost;
            cfg.SmtpPort = nextPort;
            cfg.UseSsl = nextUseSsl;
            cfg.SenderEmail = nextSenderEmail;
            cfg.SenderName = nextSenderName;
            cfg.EncryptedAppPassword = nextEncryptedPassword;
            cfg.RecipientEmails = normalizedRecipients;
            cfg.ScheduleFrequency = nextFrequency;
            cfg.SendHourLocal = nextHour;
            cfg.SendMinuteLocal = nextMinute;
            cfg.TimeZoneId = nextTimeZoneId;
            cfg.IncludeAiExecutiveSummary = nextIncludeAi;
            cfg.UpdatedAtUtc = DateTime.UtcNow;

            _auditLogService.AddLog(
                actorEmail,
                actorName,
                "UPDATE_EMAIL_REPORT_CONFIG",
                "EmailReportConfig",
                cfg.Id == 0 ? null : cfg.Id,
                $"Cập nhật cấu hình báo cáo Gmail: Enabled={cfg.IsEnabled}, Frequency={cfg.ScheduleFrequency}, Time={cfg.SendHourLocal:D2}:{cfg.SendMinuteLocal:D2}, Recipients={parsedRecipients.Count}");

            await _context.SaveChangesAsync(cancellationToken);

            return ServiceResult<EmailReportConfigDto>.Ok(MapToDto(cfg, isAdmin));
        }

        public async Task<ServiceResult<SendEmailReportNowResponseDto>> SendReportNowAsync(
            SendEmailReportNowRequestDto? request,
            string actorEmail,
            string actorName,
            CancellationToken cancellationToken = default,
            bool isAdmin = true)
        {
            var cfg = await GetOrCreateTrackedConfigAsync(cancellationToken);

            var hasOverride = !string.IsNullOrWhiteSpace(request?.OverrideRecipientEmails);
            if (!isAdmin && hasOverride)
            {
                return ServiceResult<SendEmailReportNowResponseDto>.Fail(
                    403,
                    "Chỉ Quản trị viên (Admin) mới được ghi đè danh sách email nhận ngoài cấu hình đã lưu.");
            }

            var rawRecipients = hasOverride
                ? request!.OverrideRecipientEmails!
                : cfg.RecipientEmails;

            if (!TryParseEmailList(rawRecipients, out var recipients, out var invalidEmail))
            {
                return ServiceResult<SendEmailReportNowResponseDto>.Fail(
                    400,
                    $"Địa chỉ email nhận '{invalidEmail}' không hợp lệ.");
            }

            if (recipients.Count == 0)
            {
                return ServiceResult<SendEmailReportNowResponseDto>.Fail(
                    400,
                    "Chưa có danh sách email nhận. Vui lòng nhập email nhận rồi thử lại.");
            }

            if (string.IsNullOrWhiteSpace(cfg.SenderEmail) || !IsValidSingleEmail(cfg.SenderEmail))
            {
                return ServiceResult<SendEmailReportNowResponseDto>.Fail(
                    400,
                    "Chưa cấu hình Gmail người gửi hợp lệ. Vui lòng cập nhật cấu hình trước khi gửi.");
            }

            var plainAppPassword = EmailAppPasswordProtector.Unprotect(_dataProtectionProvider, cfg.EncryptedAppPassword);
            if (string.IsNullOrWhiteSpace(plainAppPassword))
            {
                return ServiceResult<SendEmailReportNowResponseDto>.Fail(
                    400,
                    "Chưa cấu hình App Password Gmail hoặc khóa giải mã không khả dụng. Vui lòng nhập lại App Password.");
            }

            var result = await ExecuteAndLogSendAsync(
                cfg,
                recipients,
                plainAppPassword,
                triggerType: "ManualTest",
                actorEmail: string.IsNullOrWhiteSpace(actorEmail) ? "admin@khoxr.local" : actorEmail,
                actorName: string.IsNullOrWhiteSpace(actorName) ? "Quản trị viên" : actorName,
                auditAction: "SEND_EMAIL_REPORT_MANUAL",
                utcNow: DateTime.UtcNow,
                markTodayAsSent: false,
                cancellationToken: cancellationToken);

            if (!result.Success)
            {
                return ServiceResult<SendEmailReportNowResponseDto>.Fail(502, result.Message);
            }

            return ServiceResult<SendEmailReportNowResponseDto>.Ok(result);
        }

        public async Task<bool> ProcessScheduledReportIfDueAsync(
            DateTime? utcNowOverride = null,
            CancellationToken cancellationToken = default)
        {
            var utcNow = utcNowOverride ?? DateTime.UtcNow;

            var preCheck = await _context.EmailReportConfigs
                .AsNoTracking()
                .OrderBy(c => c.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (!IsReportScheduleDue(preCheck, utcNow, out _))
            {
                return false;
            }

            var connStr = _context.Database.GetConnectionString();
            var sentSuccessfully = false;

            await MigrationLockHelper.TryExecuteWithAppLockAsync(
                connStr,
                DistributedLockResource,
                lockTimeoutMs: 2500,
                _logger,
                async () =>
                {
                    var cfg = await _context.EmailReportConfigs
                        .OrderBy(c => c.Id)
                        .FirstOrDefaultAsync(cancellationToken);

                    if (!IsReportScheduleDue(cfg, utcNow, out var todayLocal))
                    {
                        return;
                    }

                    if (!TryParseEmailList(cfg!.RecipientEmails, out var recipients, out _) ||
                        recipients.Count == 0 ||
                        string.IsNullOrWhiteSpace(cfg.SenderEmail) ||
                        !IsValidSingleEmail(cfg.SenderEmail))
                    {
                        return;
                    }

                    var plainAppPassword = EmailAppPasswordProtector.Unprotect(
                        _dataProtectionProvider,
                        cfg.EncryptedAppPassword);

                    if (string.IsNullOrWhiteSpace(plainAppPassword))
                    {
                        return;
                    }

                    // Cooldown 15 minutes after a failed scheduled attempt to avoid 60s error log flooding
                    if (string.Equals(cfg.LastRunStatus, "Failed", StringComparison.OrdinalIgnoreCase) &&
                        cfg.UpdatedAtUtc > utcNow.AddMinutes(-15))
                    {
                        return;
                    }

                    var sendOutcome = await ExecuteAndLogSendAsync(
                        cfg,
                        recipients,
                        plainAppPassword,
                        triggerType: "Scheduled",
                        actorEmail: "system@khoxr.local",
                        actorName: "Hệ thống tự động",
                        auditAction: "SEND_EMAIL_REPORT_SCHEDULED",
                        utcNow: utcNow,
                        markTodayAsSent: true,
                        todayLocalOverride: todayLocal,
                        cancellationToken: cancellationToken);

                    sentSuccessfully = sendOutcome.Success;
                },
                cancellationToken);

            return sentSuccessfully;
        }

        public async Task<List<EmailReportLogDto>> GetLogsAsync(
            int limit = 20,
            CancellationToken cancellationToken = default)
        {
            var safeLimit = Math.Clamp(limit, 1, 100);
            return await _context.EmailReportLogs
                .AsNoTracking()
                .OrderByDescending(l => l.CreatedAtUtc)
                .ThenByDescending(l => l.Id)
                .Take(safeLimit)
                .Select(l => new EmailReportLogDto
                {
                    Id = l.Id,
                    TriggerType = l.TriggerType,
                    Recipients = l.Recipients,
                    Subject = l.Subject,
                    UsedAiSummary = l.UsedAiSummary,
                    IsSuccess = l.IsSuccess,
                    ErrorSummary = l.ErrorSummary,
                    CreatedAtUtc = l.CreatedAtUtc
                })
                .ToListAsync(cancellationToken);
        }

        private async Task<SendEmailReportNowResponseDto> ExecuteAndLogSendAsync(
            EmailReportConfig cfg,
            List<string> recipients,
            string plainAppPassword,
            string triggerType,
            string actorEmail,
            string actorName,
            string auditAction,
            DateTime utcNow,
            bool markTodayAsSent,
            string? todayLocalOverride = null,
            CancellationToken cancellationToken = default)
        {
            var tz = ResolveTimeZone(cfg.TimeZoneId);
            var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), tz);
            var todayLocal = todayLocalOverride ?? localNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            var snapshot = await BuildReportSnapshotAsync(cfg, utcNow, localNow, tz, cancellationToken);

            var (executiveSummaryText, usedAiSummary, modelUsed) = await BuildExecutiveSummaryAsync(
                snapshot,
                cfg.IncludeAiExecutiveSummary,
                cancellationToken);

            var isWeekly = string.Equals(cfg.ScheduleFrequency, "Weekly", StringComparison.OrdinalIgnoreCase);
            var subject = isWeekly
                ? $"[KhoXR] Báo cáo Kinh doanh Tuần ({snapshot.PeriodLabel})"
                : $"[KhoXR] Báo cáo Kinh doanh Ngày {localNow:dd/MM/yyyy}";
            if (subject.Length > 256)
            {
                subject = subject[..256];
            }

            var htmlBody = EmailReportHtmlBuilder.BuildHtml(
                snapshot,
                cfg.SenderName,
                executiveSummaryText,
                cfg.IncludeAiExecutiveSummary,
                usedAiSummary,
                modelUsed);

            var recipientsJoined = string.Join(", ", recipients);
            if (recipientsJoined.Length > 1000)
            {
                recipientsJoined = recipientsJoined[..1000];
            }

            try
            {
                await _emailSender.SendHtmlEmailAsync(new EmailSendMessage
                {
                    SmtpHost = cfg.SmtpHost,
                    SmtpPort = cfg.SmtpPort,
                    UseSsl = cfg.UseSsl,
                    SenderEmail = cfg.SenderEmail,
                    SenderName = cfg.SenderName,
                    AppPassword = plainAppPassword,
                    Recipients = recipients,
                    Subject = subject,
                    HtmlBody = htmlBody
                }, cancellationToken);

                var log = new EmailReportLog
                {
                    TriggerType = triggerType,
                    Recipients = recipientsJoined,
                    Subject = subject,
                    UsedAiSummary = usedAiSummary,
                    IsSuccess = true,
                    ErrorSummary = null,
                    CreatedAtUtc = utcNow
                };
                _context.EmailReportLogs.Add(log);

                if (markTodayAsSent)
                {
                    cfg.LastSentDateLocal = todayLocal;
                }
                cfg.LastSentAtUtc = utcNow;
                cfg.LastRunStatus = "Success";
                cfg.LastRunMessage = $"Đã gửi thành công tới {recipients.Count} người nhận ({(usedAiSummary ? $"AI: {modelUsed}" : "Phân tích định lượng SQL")}).";
                if (cfg.LastRunMessage.Length > 512) cfg.LastRunMessage = cfg.LastRunMessage[..512];
                cfg.UpdatedAtUtc = utcNow;

                _auditLogService.AddLog(
                    actorEmail,
                    actorName,
                    auditAction,
                    "EmailReportConfig",
                    cfg.Id == 0 ? null : cfg.Id,
                    $"Gửi báo cáo ({triggerType}) thành công tới {recipientsJoined}. Subject: {subject}. AI={usedAiSummary}.");

                await _context.SaveChangesAsync(cancellationToken);

                return new SendEmailReportNowResponseDto
                {
                    Success = true,
                    Message = $"Đã gửi báo cáo thành công tới {recipients.Count} người nhận.",
                    Subject = subject,
                    Recipients = recipientsJoined,
                    UsedAiSummary = usedAiSummary,
                    ModelUsed = modelUsed,
                    SentAtUtc = utcNow,
                    LogId = log.Id
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send automated email report ({TriggerType}) via host {SmtpHost}:{SmtpPort}.",
                    triggerType, cfg.SmtpHost, cfg.SmtpPort);

                var safePublicMessage = BuildSafeSmtpErrorMessage(ex);
                var safeLogError = safePublicMessage.Length > 512 ? safePublicMessage[..512] : safePublicMessage;

                var failLog = new EmailReportLog
                {
                    TriggerType = triggerType,
                    Recipients = recipientsJoined,
                    Subject = subject,
                    UsedAiSummary = usedAiSummary,
                    IsSuccess = false,
                    ErrorSummary = safeLogError,
                    CreatedAtUtc = utcNow
                };
                _context.EmailReportLogs.Add(failLog);

                cfg.LastRunStatus = "Failed";
                cfg.LastRunMessage = safeLogError;
                cfg.UpdatedAtUtc = utcNow;

                _auditLogService.AddLog(
                    actorEmail,
                    actorName,
                    auditAction + "_FAILED",
                    "EmailReportConfig",
                    cfg.Id == 0 ? null : cfg.Id,
                    $"Gửi báo cáo ({triggerType}) thất bại: {safeLogError}");

                await _context.SaveChangesAsync(cancellationToken);

                return new SendEmailReportNowResponseDto
                {
                    Success = false,
                    Message = safePublicMessage,
                    Subject = subject,
                    Recipients = recipientsJoined,
                    UsedAiSummary = usedAiSummary,
                    ModelUsed = modelUsed,
                    SentAtUtc = utcNow,
                    LogId = failLog.Id
                };
            }
        }

        private async Task<EmailReportSnapshot> BuildReportSnapshotAsync(
            EmailReportConfig cfg,
            DateTime utcNow,
            DateTime localNow,
            TimeZoneInfo tz,
            CancellationToken cancellationToken)
        {
            var isWeekly = string.Equals(cfg.ScheduleFrequency, "Weekly", StringComparison.OrdinalIgnoreCase);
            var localEndDate = localNow.Date;
            var localStartDate = isWeekly ? localEndDate.AddDays(-6) : localEndDate;

            var periodStartUtc = TimeZoneInfo.ConvertTimeToUtc(
                DateTime.SpecifyKind(localStartDate, DateTimeKind.Unspecified),
                tz);
            var periodEndUtc = TimeZoneInfo.ConvertTimeToUtc(
                DateTime.SpecifyKind(localEndDate.AddDays(1), DateTimeKind.Unspecified),
                tz);

            var periodOrdersQuery = _context.Orders
                .AsNoTracking()
                .Where(o => o.OrderDate >= periodStartUtc && o.OrderDate < periodEndUtc);

            var periodOrdersAgg = await periodOrdersQuery
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    TotalOrders = g.Count(),
                    CompletedOrders = g.Count(o => o.Status == "COMPLETED"),
                    PendingOrders = g.Count(o => o.Status == "PENDING"),
                    CancelledOrders = g.Count(o => o.Status == "CANCELLED"),
                    OrderRevenue = g.Sum(o => o.Status != "CANCELLED" ? (decimal?)o.TotalAmount : 0m) ?? 0m,
                    OrderPaidAmount = g.Sum(o => o.Status != "CANCELLED" ? (decimal?)o.PaidAmount : 0m) ?? 0m
                })
                .FirstOrDefaultAsync(cancellationToken);

            var periodReturnedTotal = await (
                from r in _context.OrderReturns.AsNoTracking()
                join o in periodOrdersQuery on r.OrderId equals o.Id
                where o.Status != "CANCELLED"
                select (decimal?)r.TotalRefundAmount)
                .SumAsync(cancellationToken) ?? 0m;

            var ledgerCollectedInPeriod = await _context.OrderPayments
                .AsNoTracking()
                .Where(p => p.CreatedAt >= periodStartUtc && p.CreatedAt < periodEndUtc)
                .SumAsync(p => (decimal?)p.Amount, cancellationToken) ?? 0m;

            // Include legacy orders with no OrderPayments rows yet, without masking negative refund entries on ledger-backed orders.
            var legacyUnledgeredPaidInPeriod = await periodOrdersQuery
                .Where(o => o.Status != "CANCELLED" && !o.Payments.Any())
                .SumAsync(o => (decimal?)o.PaidAmount, cancellationToken) ?? 0m;

            var collectedRevenue = Math.Max(0m, ledgerCollectedInPeriod + legacyUnledgeredPaidInPeriod);

            var debtAgg = await _context.Orders
                .AsNoTracking()
                .Where(o => o.Status != "CANCELLED" && o.TotalAmount > o.PaidAmount)
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    TotalDebt = g.Sum(o => (decimal?)(o.TotalAmount - o.PaidAmount)) ?? 0m,
                    DebtCount = g.Count()
                })
                .FirstOrDefaultAsync(cancellationToken);

            var activeReturnedDebtDelta = await (
                from r in _context.OrderReturns.AsNoTracking()
                join o in _context.Orders.AsNoTracking() on r.OrderId equals o.Id
                where o.Status != "CANCELLED"
                group r by new { r.OrderId, o.TotalAmount, o.PaidAmount } into g
                select new
                {
                    g.Key.TotalAmount,
                    g.Key.PaidAmount,
                    ReturnedAmount = g.Sum(x => x.TotalRefundAmount)
                })
                .ToListAsync(cancellationToken);

            var adjustedTotalDebt = debtAgg?.TotalDebt ?? 0m;
            var adjustedDebtCount = debtAgg?.DebtCount ?? 0;
            foreach (var row in activeReturnedDebtDelta)
            {
                var netTotal = Math.Max(0m, row.TotalAmount - row.ReturnedAmount);
                var grossDebt = Math.Max(0m, row.TotalAmount - row.PaidAmount);
                var netDebt = Math.Max(0m, netTotal - row.PaidAmount);
                adjustedTotalDebt -= Math.Max(0m, grossDebt - netDebt);
                if ((row.TotalAmount - row.PaidAmount) > 0.01m && (netTotal - row.PaidAmount) <= 0.01m)
                {
                    adjustedDebtCount--;
                }
            }
            adjustedTotalDebt = Math.Max(0m, adjustedTotalDebt);
            adjustedDebtCount = Math.Max(0, adjustedDebtCount);

            if (periodOrdersAgg != null)
            {
                periodOrdersAgg = new
                {
                    periodOrdersAgg.TotalOrders,
                    periodOrdersAgg.CompletedOrders,
                    periodOrdersAgg.PendingOrders,
                    periodOrdersAgg.CancelledOrders,
                    OrderRevenue = Math.Max(0m, periodOrdersAgg.OrderRevenue - periodReturnedTotal),
                    periodOrdersAgg.OrderPaidAmount
                };
            }
            debtAgg = new { TotalDebt = adjustedTotalDebt, DebtCount = adjustedDebtCount };

            var productAgg = await _context.Products
                .AsNoTracking()
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    TotalProducts = g.Count(),
                    TotalStockQuantity = g.Sum(p => (int?)p.StockQuantity) ?? 0,
                    TotalInventoryCostValue = g.Sum(p => (decimal?)(p.CostPrice * p.StockQuantity)) ?? 0m,
                    TotalInventoryRetailValue = g.Sum(p => (decimal?)(p.Price * p.StockQuantity)) ?? 0m,
                    LowStockCount = g.Count(p => p.StockQuantity <= p.MinStockLevel)
                })
                .FirstOrDefaultAsync(cancellationToken);

            var topSelling = await (
                from oi in _context.OrderItems.AsNoTracking()
                join o in _context.Orders.AsNoTracking() on oi.OrderId equals o.Id
                join p in _context.Products.AsNoTracking() on oi.ProductId equals p.Id
                where o.Status != "CANCELLED" && o.OrderDate >= periodStartUtc && o.OrderDate < periodEndUtc
                group new { oi, p } by new { p.Id, p.Sku, p.Name } into g
                orderby g.Sum(x => x.oi.Quantity) descending,
                        g.Sum(x => (decimal?)(x.oi.Quantity * x.oi.Price)) descending,
                        g.Key.Id
                select new EmailReportTopProductItem
                {
                    Sku = g.Key.Sku,
                    Name = g.Key.Name,
                    TotalSold = g.Sum(x => x.oi.Quantity),
                    TotalRevenue = g.Sum(x => (decimal?)(x.oi.Quantity * x.oi.Price)) ?? 0m
                })
                .Take(5)
                .ToListAsync(cancellationToken);

            var lowStockProducts = await _context.Products
                .AsNoTracking()
                .Where(p => p.StockQuantity <= p.MinStockLevel)
                .OrderBy(p => p.StockQuantity)
                .ThenBy(p => p.Id)
                .Take(10)
                .Select(p => new EmailReportLowStockItem
                {
                    Sku = p.Sku,
                    Name = p.Name,
                    StockQuantity = p.StockQuantity,
                    MinStockLevel = p.MinStockLevel
                })
                .ToListAsync(cancellationToken);

            var todayLocalDate = localNow.Date;
            var expiryUpperExclusive = todayLocalDate.AddDays(31);

            var rawExpiringBatches = await (
                from b in _context.ProductBatches.AsNoTracking()
                join p in _context.Products.AsNoTracking() on b.ProductId equals p.Id
                where b.Quantity > 0 && b.ExpiryDate != null && b.ExpiryDate < expiryUpperExclusive
                orderby b.ExpiryDate, b.Id
                select new
                {
                    ProductId = p.Id,
                    p.Sku,
                    p.Name,
                    b.BatchNumber,
                    b.Quantity,
                    ExpiryDate = b.ExpiryDate!.Value
                })
                .Take(10)
                .ToListAsync(cancellationToken);

            var expiringBatches = rawExpiringBatches
                .Select(b => new EmailReportExpiringBatchItem
                {
                    ProductId = b.ProductId,
                    Sku = b.Sku,
                    Name = b.Name,
                    BatchNumber = b.BatchNumber,
                    Quantity = b.Quantity,
                    ExpiryDate = b.ExpiryDate,
                    DaysRemaining = (int)(b.ExpiryDate.Date - todayLocalDate).TotalDays
                })
                .ToList();

            if (expiringBatches.Count < 10)
            {
                var coveredProductIds = expiringBatches.Select(x => x.ProductId).Distinct().ToList();
                var remainingSlots = 10 - expiringBatches.Count;
                var productFallbackExpiring = await _context.Products
                    .AsNoTracking()
                    .Where(p => p.StockQuantity > 0
                                && p.ExpiryDate != null
                                && p.ExpiryDate < expiryUpperExclusive
                                && !coveredProductIds.Contains(p.Id))
                    .OrderBy(p => p.ExpiryDate)
                    .ThenBy(p => p.Id)
                    .Take(remainingSlots)
                    .Select(p => new
                    {
                        p.Id,
                        p.Sku,
                        p.Name,
                        p.StockQuantity,
                        ExpiryDate = p.ExpiryDate!.Value
                    })
                    .ToListAsync(cancellationToken);

                foreach (var prod in productFallbackExpiring)
                {
                    expiringBatches.Add(new EmailReportExpiringBatchItem
                    {
                        ProductId = prod.Id,
                        Sku = prod.Sku,
                        Name = prod.Name,
                        BatchNumber = string.Empty,
                        Quantity = prod.StockQuantity,
                        ExpiryDate = prod.ExpiryDate,
                        DaysRemaining = (int)(prod.ExpiryDate.Date - todayLocalDate).TotalDays
                    });
                }
            }

            var periodLabel = isWeekly
                ? $"{localStartDate:dd/MM/yyyy} – {localEndDate:dd/MM/yyyy}"
                : $"{localEndDate:dd/MM/yyyy}";

            return new EmailReportSnapshot
            {
                FrequencyLabel = isWeekly ? "Báo cáo Tuần (7 ngày)" : "Báo cáo Ngày",
                PeriodLabel = periodLabel,
                GeneratedLocalTimeText = $"{localNow:HH:mm dd/MM/yyyy}",
                TotalOrders = periodOrdersAgg?.TotalOrders ?? 0,
                CompletedOrders = periodOrdersAgg?.CompletedOrders ?? 0,
                PendingOrders = periodOrdersAgg?.PendingOrders ?? 0,
                CancelledOrders = periodOrdersAgg?.CancelledOrders ?? 0,
                OrderRevenue = periodOrdersAgg?.OrderRevenue ?? 0m,
                CollectedRevenue = collectedRevenue,
                TotalCustomerDebt = debtAgg?.TotalDebt ?? 0m,
                DebtOrdersCount = debtAgg?.DebtCount ?? 0,
                TotalProducts = productAgg?.TotalProducts ?? 0,
                TotalStockQuantity = productAgg?.TotalStockQuantity ?? 0,
                TotalInventoryCostValue = productAgg?.TotalInventoryCostValue ?? 0m,
                TotalInventoryRetailValue = productAgg?.TotalInventoryRetailValue ?? 0m,
                LowStockTotalCount = productAgg?.LowStockCount ?? 0,
                TopSellingProducts = topSelling,
                LowStockProducts = lowStockProducts,
                ExpiringBatches = expiringBatches
            };
        }

        private async Task<(string SummaryText, bool UsedLiveAi, string ModelUsed)> BuildExecutiveSummaryAsync(
            EmailReportSnapshot snapshot,
            bool includeAiExecutiveSummary,
            CancellationToken cancellationToken)
        {
            if (!includeAiExecutiveSummary)
            {
                return (string.Empty, false, "Disabled");
            }

            var promptBuilder = new StringBuilder();
            promptBuilder.AppendLine($"Kỳ báo cáo: {snapshot.FrequencyLabel} ({snapshot.PeriodLabel})");
            promptBuilder.AppendLine($"- Doanh thu thực thu: {EmailReportHtmlBuilder.FormatVnd(snapshot.CollectedRevenue)} (Tổng giá trị đơn không hủy: {EmailReportHtmlBuilder.FormatVnd(snapshot.OrderRevenue)})");
            promptBuilder.AppendLine($"- Đơn hàng: Tổng {snapshot.TotalOrders} | Hoàn thành: {snapshot.CompletedOrders} | Chờ xử lý: {snapshot.PendingOrders} | Hủy: {snapshot.CancelledOrders}");
            promptBuilder.AppendLine($"- Tổng giá trị tồn kho (giá vốn): {EmailReportHtmlBuilder.FormatVnd(snapshot.TotalInventoryCostValue)} (Giá niêm yết: {EmailReportHtmlBuilder.FormatVnd(snapshot.TotalInventoryRetailValue)}, Tổng SL: {snapshot.TotalStockQuantity} sp)");
            promptBuilder.AppendLine($"- Công nợ phải thu hiện hữu: {EmailReportHtmlBuilder.FormatVnd(snapshot.TotalCustomerDebt)} trên {snapshot.DebtOrdersCount} đơn chưa thu đủ");

            if (snapshot.TopSellingProducts.Count > 0)
            {
                promptBuilder.AppendLine("- Top sản phẩm bán chạy:");
                foreach (var p in snapshot.TopSellingProducts)
                {
                    promptBuilder.AppendLine($"  * [{p.Sku}] {p.Name}: {p.TotalSold} sp, doanh thu {EmailReportHtmlBuilder.FormatVnd(p.TotalRevenue)}");
                }
            }

            if (snapshot.LowStockProducts.Count > 0)
            {
                promptBuilder.AppendLine($"- Sản phẩm sắp hết tồn ({snapshot.LowStockTotalCount} mã):");
                foreach (var p in snapshot.LowStockProducts.Take(6))
                {
                    promptBuilder.AppendLine($"  * [{p.Sku}] {p.Name}: Tồn {p.StockQuantity} / Min {p.MinStockLevel}");
                }
            }

            if (snapshot.ExpiringBatches.Count > 0)
            {
                promptBuilder.AppendLine("- Lô hàng sắp hết hạn <= 30 ngày:");
                foreach (var b in snapshot.ExpiringBatches.Take(6))
                {
                    promptBuilder.AppendLine($"  * [{b.Sku}] {b.Name} (Lô {b.BatchNumber}): Tồn {b.Quantity}, còn {b.DaysRemaining} ngày ({b.ExpiryDate:dd/MM/yyyy})");
                }
            }

            const string systemInstruction =
                "Bạn là Giám đốc Vận hành (COO) của hệ thống KhoXR. " +
                "Hãy viết phần phân tích báo cáo gửi Ban Giám Đốc qua Email bằng tiếng Việt thật súc tích, chuyên nghiệp theo đúng 3 mục:\n" +
                "**1. Nhận định điều hành:** (2 câu tóm tắt hiệu suất bán hàng & thu tiền).\n" +
                "**2. Cảnh báo rủi ro tồn kho & công nợ:** (nêu rõ các mặt hàng sắp hết tồn, lô cận hạn và mức công nợ nếu có).\n" +
                "**3. 3 Hành động ưu tiên cho ngày mai:** (3 gạch đầu dòng ngắn gọn, khả thi).\n" +
                "Chỉ sử dụng số liệu được cung cấp, không bịa số liệu và không dùng thẻ HTML.";

            var llmResult = await _llmGateway.GenerateAsync(
                systemInstruction,
                promptBuilder.ToString(),
                maxOutputTokens: 900,
                cancellationToken);

            if (llmResult.Success && !string.IsNullOrWhiteSpace(llmResult.Content))
            {
                return (llmResult.Content.Trim(), true, string.IsNullOrWhiteSpace(llmResult.ModelUsed) ? "LLM" : llmResult.ModelUsed);
            }

            return (BuildQuantitativeFallbackSummary(snapshot), false, "SQL-Quantitative-Fallback");
        }

        private static string BuildQuantitativeFallbackSummary(EmailReportSnapshot snapshot)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"**1. Nhận định điều hành:** Trong kỳ {snapshot.PeriodLabel}, hệ thống ghi nhận **{snapshot.TotalOrders} đơn hàng** ({snapshot.CompletedOrders} hoàn thành, {snapshot.PendingOrders} chờ xử lý, {snapshot.CancelledOrders} hủy) với doanh thu thực thu đạt **{EmailReportHtmlBuilder.FormatVnd(snapshot.CollectedRevenue)}** trên tổng giá trị đơn **{EmailReportHtmlBuilder.FormatVnd(snapshot.OrderRevenue)}**.");

            var riskParts = new List<string>();
            if (snapshot.LowStockTotalCount > 0)
            {
                var sampleLow = string.Join(", ", snapshot.LowStockProducts.Take(3).Select(x => $"{x.Name} ({x.StockQuantity}/{x.MinStockLevel})"));
                riskParts.Add($"{snapshot.LowStockTotalCount} mặt hàng chạm mức tồn tối thiểu ({sampleLow})");
            }
            if (snapshot.ExpiringBatches.Count > 0)
            {
                var sampleExp = string.Join(", ", snapshot.ExpiringBatches.Take(3).Select(x => $"{x.Name} ({x.DaysRemaining} ngày)"));
                riskParts.Add($"{snapshot.ExpiringBatches.Count} lô hàng cận/quá hạn <= 30 ngày ({sampleExp})");
            }
            if (snapshot.TotalCustomerDebt > 0m)
            {
                riskParts.Add($"công nợ phải thu đang ở mức {EmailReportHtmlBuilder.FormatVnd(snapshot.TotalCustomerDebt)} ({snapshot.DebtOrdersCount} đơn)");
            }

            var riskText = riskParts.Count > 0
                ? string.Join("; ", riskParts) + "."
                : "Chưa phát hiện rủi ro nghiêm trọng về tồn kho, hạn sử dụng hay công nợ.";
            sb.AppendLine($"**2. Cảnh báo rủi ro tồn kho & công nợ:** {riskText}");

            sb.AppendLine("**3. 3 Hành động ưu tiên cho ngày mai:**");
            sb.AppendLine(snapshot.PendingOrders > 0
                ? $"- Đẩy nhanh xử lý và xuất kho **{snapshot.PendingOrders} đơn hàng đang chờ (PENDING)** để tránh hết hạn giữ tồn."
                : "- Rà soát chất lượng giao vận và chăm sóc nhóm khách hàng có đơn hoàn thành cao nhất.");
            sb.AppendLine(snapshot.LowStockTotalCount > 0
                ? $"- Lập phiếu nhập bổ sung cho **{snapshot.LowStockTotalCount} sản phẩm sắp hết tồn**, ưu tiên các mã top bán chạy."
                : "- Duy trì định mức tồn kho an toàn và theo dõi sức mua nhóm sản phẩm chủ lực.");
            sb.Append(snapshot.ExpiringBatches.Count > 0
                ? $"- Ưu tiên xuất theo FEFO / khuyến mãi xả nhanh **{snapshot.ExpiringBatches.Count} lô cận hạn <= 30 ngày** và đôn đốc thu hồi công nợ."
                : snapshot.TotalCustomerDebt > 0m
                    ? $"- Nhắc thanh toán các đơn công nợ quá hạn để thu hồi {EmailReportHtmlBuilder.FormatVnd(snapshot.TotalCustomerDebt)}."
                    : "- Tiếp tục duy trì vòng quay tồn kho và kiểm kê đối chiếu định kỳ.");

            return sb.ToString();
        }

        private static bool IsReportScheduleDue(
            EmailReportConfig? cfg,
            DateTime utcNow,
            out string todayLocal)
        {
            todayLocal = string.Empty;
            if (cfg == null || !cfg.IsEnabled)
            {
                return false;
            }

            var tz = ResolveTimeZone(cfg.TimeZoneId);
            var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), tz);
            todayLocal = localNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            if (string.Equals(cfg.LastSentDateLocal, todayLocal, StringComparison.Ordinal))
            {
                return false;
            }

            if (string.Equals(cfg.ScheduleFrequency, "Weekly", StringComparison.OrdinalIgnoreCase) &&
                localNow.DayOfWeek != DayOfWeek.Sunday)
            {
                return false;
            }

            var currentMinutes = (localNow.Hour * 60) + localNow.Minute;
            var scheduledMinutes = (cfg.SendHourLocal * 60) + cfg.SendMinuteLocal;
            return currentMinutes >= scheduledMinutes;
        }

        public static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
        {
            var id = string.IsNullOrWhiteSpace(timeZoneId) ? "Asia/Ho_Chi_Minh" : timeZoneId.Trim();
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
                if (string.Equals(id, "Asia/Ho_Chi_Minh", StringComparison.OrdinalIgnoreCase))
                {
                    try { return TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time"); }
                    catch { /* fallback below */ }
                }
                else if (string.Equals(id, "SE Asia Standard Time", StringComparison.OrdinalIgnoreCase))
                {
                    try { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh"); }
                    catch { /* fallback below */ }
                }

                return TimeZoneInfo.CreateCustomTimeZone("ICT", TimeSpan.FromHours(7), "Indochina Time", "Indochina Time");
            }
        }

        private async Task<EmailReportConfig> GetOrCreateConfigAsNoTrackingAsync(CancellationToken cancellationToken)
        {
            var cfg = await _context.EmailReportConfigs
                .AsNoTracking()
                .OrderBy(c => c.Id)
                .FirstOrDefaultAsync(cancellationToken);

            return cfg ?? CreateDefaultConfig();
        }

        private async Task<EmailReportConfig> GetOrCreateTrackedConfigAsync(CancellationToken cancellationToken)
        {
            var cfg = await _context.EmailReportConfigs
                .OrderBy(c => c.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (cfg != null)
            {
                return cfg;
            }

            cfg = CreateDefaultConfig();
            _context.EmailReportConfigs.Add(cfg);
            return cfg;
        }

        private static EmailReportConfig CreateDefaultConfig() => new()
        {
            IsEnabled = false,
            SmtpHost = "smtp.gmail.com",
            SmtpPort = 587,
            UseSsl = true,
            SenderEmail = string.Empty,
            SenderName = "KhoXR Báo Cáo Tự Động",
            EncryptedAppPassword = string.Empty,
            RecipientEmails = string.Empty,
            ScheduleFrequency = "Daily",
            SendHourLocal = 21,
            SendMinuteLocal = 0,
            TimeZoneId = "Asia/Ho_Chi_Minh",
            IncludeAiExecutiveSummary = true,
            UpdatedAtUtc = DateTime.UtcNow
        };

        private static EmailReportConfigDto MapToDto(EmailReportConfig cfg, bool isAdmin) => new()
        {
            Id = cfg.Id,
            IsEnabled = cfg.IsEnabled,
            SmtpHost = cfg.SmtpHost,
            SmtpPort = cfg.SmtpPort,
            UseSsl = cfg.UseSsl,
            SenderEmail = cfg.SenderEmail,
            SenderName = cfg.SenderName,
            HasAppPassword = !string.IsNullOrWhiteSpace(cfg.EncryptedAppPassword),
            RecipientEmails = cfg.RecipientEmails,
            ScheduleFrequency = cfg.ScheduleFrequency,
            SendHourLocal = cfg.SendHourLocal,
            SendMinuteLocal = cfg.SendMinuteLocal,
            TimeZoneId = cfg.TimeZoneId,
            IncludeAiExecutiveSummary = cfg.IncludeAiExecutiveSummary,
            LastSentDateLocal = cfg.LastSentDateLocal,
            LastSentAtUtc = cfg.LastSentAtUtc,
            LastRunStatus = cfg.LastRunStatus,
            LastRunMessage = cfg.LastRunMessage,
            UpdatedAtUtc = cfg.UpdatedAtUtc,
            CanEditSmtpCredentials = isAdmin
        };

        private static bool IsValidSingleEmail(string email)
        {
            var trimmed = email.Trim();
            if (!StrictEmailRegex().IsMatch(trimmed))
            {
                return false;
            }

            try
            {
                var addr = new MailAddress(trimmed);
                return string.Equals(addr.Address, trimmed, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static bool TryParseEmailList(
            string? raw,
            out List<string> validEmails,
            out string? invalidToken)
        {
            validEmails = new List<string>();
            invalidToken = null;

            if (string.IsNullOrWhiteSpace(raw))
            {
                return true;
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var parts = raw.Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var part in parts)
            {
                var trimmed = part.Trim();
                if (string.IsNullOrEmpty(trimmed))
                {
                    continue;
                }

                if (!IsValidSingleEmail(trimmed))
                {
                    invalidToken = trimmed;
                    return false;
                }

                if (seen.Add(trimmed))
                {
                    validEmails.Add(trimmed);
                }
            }

            return true;
        }

        private static string? NormalizeFrequency(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return "Daily";
            }

            var trimmed = raw.Trim();
            if (trimmed.Equals("Daily", StringComparison.OrdinalIgnoreCase)) return "Daily";
            if (trimmed.Equals("Weekly", StringComparison.OrdinalIgnoreCase)) return "Weekly";
            return null;
        }

        private static string BuildSafeSmtpErrorMessage(Exception ex)
        {
            if (ex is SmtpFailedRecipientException)
            {
                return "Không thể gửi email tới một hoặc nhiều địa chỉ người nhận. Vui lòng kiểm tra lại email nhận.";
            }

            if (ex is SmtpException smtpEx)
            {
                if (smtpEx.StatusCode == SmtpStatusCode.MustIssueStartTlsFirst ||
                    (int)smtpEx.StatusCode == 535 ||
                    (int)smtpEx.StatusCode == 534)
                {
                    return "Xác thực Gmail SMTP thất bại. Vui lòng kiểm tra Gmail người gửi và App Password (16 ký tự).";
                }

                if (smtpEx.StatusCode == SmtpStatusCode.ServiceNotAvailable ||
                    smtpEx.StatusCode == SmtpStatusCode.GeneralFailure)
                {
                    return "Không thể kết nối tới máy chủ SMTP Gmail. Vui lòng kiểm tra kết nối mạng hoặc thử lại sau.";
                }

                return "Gửi email qua SMTP thất bại. Vui lòng kiểm tra cấu hình Gmail SMTP và App Password.";
            }

            if (ex is TimeoutException || ex is TaskCanceledException)
            {
                return "Kết nối tới máy chủ Gmail SMTP bị quá thời gian chờ. Vui lòng thử lại sau.";
            }

            return "Không thể gửi email báo cáo vào lúc này. Vui lòng kiểm tra cấu hình SMTP và thử lại.";
        }
    }
}
