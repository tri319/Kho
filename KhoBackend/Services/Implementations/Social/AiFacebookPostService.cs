using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using KhoBackend.Data;
using KhoBackend.DTOs.Common;
using KhoBackend.DTOs.Social;
using KhoBackend.Helpers;
using KhoBackend.Models;
using KhoBackend.Services.Implementations.Copilot;
using KhoBackend.Services.Implementations.Email;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations.Social
{
    public partial class AiFacebookPostService : IAiFacebookPostService
    {
        public const string DistributedLockResource = "KhoXR_FacebookPost_Lock";

        private readonly AppDbContext _context;
        private readonly IFacebookGraphClient _graphClient;
        private readonly ILlmGatewayService _llmGateway;
        private readonly IFileStorageProvider _storageProvider;
        private readonly IAuditLogService _auditLogService;
        private readonly IDataProtectionProvider? _dataProtectionProvider;
        private readonly ILogger<AiFacebookPostService> _logger;

        [GeneratedRegex(@"^v\d{1,3}(\.\d{1,2})?$", RegexOptions.Compiled)]
        private static partial Regex VersionRegex();

        [GeneratedRegex(@"^[a-zA-Z0-9._\-]{1,64}$", RegexOptions.Compiled)]
        private static partial Regex PageIdRegex();

        public AiFacebookPostService(
            AppDbContext context,
            IFacebookGraphClient graphClient,
            ILlmGatewayService llmGateway,
            IFileStorageProvider storageProvider,
            IAuditLogService auditLogService,
            ILogger<AiFacebookPostService> logger,
            IDataProtectionProvider? dataProtectionProvider = null)
        {
            _context = context;
            _graphClient = graphClient;
            _llmGateway = llmGateway;
            _storageProvider = storageProvider;
            _auditLogService = auditLogService;
            _logger = logger;
            _dataProtectionProvider = dataProtectionProvider;
        }

        public async Task<FacebookPageConfigDto> GetConfigAsync(
            bool isAdmin,
            CancellationToken cancellationToken = default)
        {
            var cfg = await GetOrCreateConfigAsNoTrackingAsync(cancellationToken);
            return MapToDto(cfg, isAdmin);
        }

        public async Task<ServiceResult<FacebookPageConfigDto>> UpdateConfigAsync(
            UpdateFacebookPageConfigRequestDto request,
            string actorEmail,
            string actorName,
            bool isAdmin,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
            {
                return ServiceResult<FacebookPageConfigDto>.Fail(400, "Dữ liệu cấu hình Facebook không hợp lệ.");
            }

            var cfg = await GetOrCreateTrackedConfigAsync(cancellationToken);

            if (!isAdmin)
            {
                var touchesCredentials =
                    !string.IsNullOrWhiteSpace(request.PageAccessToken) ||
                    !string.IsNullOrWhiteSpace(request.WebhookVerifyToken) ||
                    !string.IsNullOrWhiteSpace(request.AppSecret) ||
                    (request.PageId != null && !string.Equals(request.PageId.Trim(), cfg.PageId, StringComparison.Ordinal)) ||
                    (request.PageName != null && !string.Equals(request.PageName.Trim(), cfg.PageName ?? string.Empty, StringComparison.Ordinal)) ||
                    (request.GraphApiVersion != null && !string.Equals(request.GraphApiVersion.Trim(), cfg.GraphApiVersion, StringComparison.OrdinalIgnoreCase));

                if (touchesCredentials)
                {
                    return ServiceResult<FacebookPageConfigDto>.Fail(
                        403,
                        "Chỉ Quản trị viên (Admin) mới có quyền thay đổi Page ID, Token hoặc Secret Webhook.");
                }
            }

            var nextVersion = request.GraphApiVersion != null
                ? request.GraphApiVersion.Trim()
                : cfg.GraphApiVersion;
            if (string.IsNullOrWhiteSpace(nextVersion))
            {
                nextVersion = "v22.0";
            }
            if (!VersionRegex().IsMatch(nextVersion) || nextVersion.Length > 16)
            {
                return ServiceResult<FacebookPageConfigDto>.Fail(400, "Phiên bản Meta Graph API không hợp lệ (VD: v22.0).");
            }

            var nextPageId = request.PageId != null ? request.PageId.Trim() : cfg.PageId;
            if (!string.IsNullOrWhiteSpace(nextPageId) && !PageIdRegex().IsMatch(nextPageId))
            {
                return ServiceResult<FacebookPageConfigDto>.Fail(400, "Facebook Page ID không hợp lệ.");
            }

            var nextPageName = request.PageName != null
                ? (string.IsNullOrWhiteSpace(request.PageName) ? null : request.PageName.Trim())
                : cfg.PageName;
            if (nextPageName != null && nextPageName.Length > 128)
            {
                nextPageName = nextPageName[..128];
            }

            var nextTriggerType = NormalizeTriggerType(request.AutoPostTriggerType ?? cfg.AutoPostTriggerType);
            if (nextTriggerType == null)
            {
                return ServiceResult<FacebookPageConfigDto>.Fail(
                    400,
                    "Điều kiện chọn hàng chỉ hỗ trợ: NearExpiry, NewArrival hoặc NearExpiryAndNew.");
            }

            var nextHour = request.ScheduleHourLocal ?? cfg.ScheduleHourLocal;
            var nextMinute = request.ScheduleMinuteLocal ?? cfg.ScheduleMinuteLocal;
            if (nextHour < 0 || nextHour > 23 || nextMinute < 0 || nextMinute > 59)
            {
                return ServiceResult<FacebookPageConfigDto>.Fail(400, "Giờ tự động đăng không hợp lệ (00:00 – 23:59).");
            }

            var nextTimeZoneId = string.IsNullOrWhiteSpace(request.TimeZoneId)
                ? cfg.TimeZoneId
                : request.TimeZoneId.Trim();
            if (nextTimeZoneId.Length > 64)
            {
                return ServiceResult<FacebookPageConfigDto>.Fail(400, "TimeZoneId không hợp lệ.");
            }

            var nextCta = request.DefaultCallToAction != null
                ? (string.IsNullOrWhiteSpace(request.DefaultCallToAction)
                    ? "Inbox ngay hoặc ghé cửa hàng để được tư vấn và giữ hàng!"
                    : request.DefaultCallToAction.Trim())
                : cfg.DefaultCallToAction;
            if (nextCta.Length > 256)
            {
                nextCta = nextCta[..256];
            }

            var nextEncryptedToken = cfg.EncryptedPageAccessToken;
            if (!string.IsNullOrWhiteSpace(request.PageAccessToken))
            {
                var cleanedToken = request.PageAccessToken.Trim();
                if (cleanedToken.Length < 12)
                {
                    return ServiceResult<FacebookPageConfigDto>.Fail(400, "Page Access Token quá ngắn, vui lòng kiểm tra lại.");
                }
                nextEncryptedToken = FacebookPageTokenProtector.Protect(_dataProtectionProvider, cleanedToken);
            }
            else if (!string.IsNullOrWhiteSpace(cfg.EncryptedPageAccessToken) &&
                     !FacebookPageTokenProtector.IsProtected(cfg.EncryptedPageAccessToken))
            {
                nextEncryptedToken = FacebookPageTokenProtector.Protect(_dataProtectionProvider, cfg.EncryptedPageAccessToken);
            }

            var nextHoldMinutes = request.MessengerOrderHoldMinutes ?? cfg.MessengerOrderHoldMinutes;
            if (nextHoldMinutes < 5 || nextHoldMinutes > 10080)
            {
                return ServiceResult<FacebookPageConfigDto>.Fail(
                    400,
                    "Thời gian giữ hàng Messenger phải từ 5 đến 10080 phút (tối đa 7 ngày).");
            }

            var nextMessengerEnabled = request.IsMessengerBotEnabled ?? cfg.IsMessengerBotEnabled;
            var nextAutoCreateOrder = request.AutoCreateOrderOnCheckoutIntent ?? cfg.AutoCreateOrderOnCheckoutIntent;
            var nextPolicyNote = request.MessengerSalesPolicyNote != null
                ? (string.IsNullOrWhiteSpace(request.MessengerSalesPolicyNote) ? null : Truncate(request.MessengerSalesPolicyNote.Trim(), 512))
                : cfg.MessengerSalesPolicyNote;

            var nextEncryptedVerifyToken = cfg.EncryptedWebhookVerifyToken;
            if (!string.IsNullOrWhiteSpace(request.WebhookVerifyToken))
            {
                var cleanVerify = request.WebhookVerifyToken.Trim();
                if (cleanVerify.Length < 4)
                {
                    return ServiceResult<FacebookPageConfigDto>.Fail(400, "Webhook Verify Token phải có ít nhất 4 ký tự.");
                }
                nextEncryptedVerifyToken = FacebookPageTokenProtector.ProtectWithPurpose(
                    _dataProtectionProvider,
                    cleanVerify,
                    FacebookPageTokenProtector.WebhookVerifyTokenPurpose);
            }
            else if (!string.IsNullOrWhiteSpace(cfg.EncryptedWebhookVerifyToken) &&
                     !FacebookPageTokenProtector.IsProtected(cfg.EncryptedWebhookVerifyToken))
            {
                nextEncryptedVerifyToken = FacebookPageTokenProtector.ProtectWithPurpose(
                    _dataProtectionProvider,
                    cfg.EncryptedWebhookVerifyToken,
                    FacebookPageTokenProtector.WebhookVerifyTokenPurpose);
            }

            var nextEncryptedAppSecret = cfg.EncryptedAppSecret;
            if (!string.IsNullOrWhiteSpace(request.AppSecret))
            {
                var cleanSecret = request.AppSecret.Trim();
                if (cleanSecret.Length < 8)
                {
                    return ServiceResult<FacebookPageConfigDto>.Fail(400, "Facebook App Secret phải có ít nhất 8 ký tự.");
                }
                nextEncryptedAppSecret = FacebookPageTokenProtector.ProtectWithPurpose(
                    _dataProtectionProvider,
                    cleanSecret,
                    FacebookPageTokenProtector.AppSecretPurpose);
            }
            else if (!string.IsNullOrWhiteSpace(cfg.EncryptedAppSecret) &&
                     !FacebookPageTokenProtector.IsProtected(cfg.EncryptedAppSecret))
            {
                nextEncryptedAppSecret = FacebookPageTokenProtector.ProtectWithPurpose(
                    _dataProtectionProvider,
                    cfg.EncryptedAppSecret,
                    FacebookPageTokenProtector.AppSecretPurpose);
            }

            var nextEnabled = request.IsAutoPostEnabled ?? cfg.IsAutoPostEnabled;
            if (nextEnabled)
            {
                if (string.IsNullOrWhiteSpace(nextPageId))
                {
                    return ServiceResult<FacebookPageConfigDto>.Fail(400, "Vui lòng nhập Facebook Page ID trước khi bật tự động đăng.");
                }
                if (string.IsNullOrWhiteSpace(nextEncryptedToken))
                {
                    return ServiceResult<FacebookPageConfigDto>.Fail(400, "Vui lòng nhập Page Access Token trước khi bật tự động đăng.");
                }
            }

            cfg.IsAutoPostEnabled = nextEnabled;
            cfg.GraphApiVersion = nextVersion;
            cfg.PageId = nextPageId;
            cfg.PageName = nextPageName;
            cfg.EncryptedPageAccessToken = nextEncryptedToken;
            cfg.AutoPostTriggerType = nextTriggerType;
            cfg.ScheduleHourLocal = nextHour;
            cfg.ScheduleMinuteLocal = nextMinute;
            cfg.TimeZoneId = nextTimeZoneId;
            cfg.DefaultCallToAction = nextCta;
            cfg.IsMessengerBotEnabled = nextMessengerEnabled;
            cfg.EncryptedWebhookVerifyToken = nextEncryptedVerifyToken;
            cfg.EncryptedAppSecret = nextEncryptedAppSecret;
            cfg.MessengerOrderHoldMinutes = nextHoldMinutes;
            cfg.AutoCreateOrderOnCheckoutIntent = nextAutoCreateOrder;
            cfg.MessengerSalesPolicyNote = nextPolicyNote;
            cfg.UpdatedAtUtc = DateTime.UtcNow;

            _auditLogService.AddLog(
                actorEmail,
                actorName,
                "UPDATE_FACEBOOK_PAGE_CONFIG",
                "FacebookPageConfig",
                cfg.Id == 0 ? null : cfg.Id,
                $"Cập nhật cấu hình Fanpage/Messenger: AutoPost={cfg.IsAutoPostEnabled}, MessengerBot={cfg.IsMessengerBotEnabled}, HoldMin={cfg.MessengerOrderHoldMinutes}, PageId={cfg.PageId}");

            await _context.SaveChangesAsync(cancellationToken);

            return ServiceResult<FacebookPageConfigDto>.Ok(MapToDto(cfg, isAdmin));
        }

        public async Task<ServiceResult<VerifyFacebookConnectionResponseDto>> VerifyConnectionAsync(
            VerifyFacebookConnectionRequestDto? request,
            bool isAdmin,
            CancellationToken cancellationToken = default)
        {
            var cfg = await GetOrCreateTrackedConfigAsync(cancellationToken);

            var hasOverrideCreds = request != null &&
                (!string.IsNullOrWhiteSpace(request.PageAccessToken) ||
                 (!string.IsNullOrWhiteSpace(request.PageId) &&
                  !string.Equals(request.PageId.Trim(), cfg.PageId, StringComparison.Ordinal)));

            if (!isAdmin && hasOverrideCreds)
            {
                return ServiceResult<VerifyFacebookConnectionResponseDto>.Fail(
                    403,
                    "Chỉ Quản trị viên (Admin) mới được kiểm tra bằng Page ID hoặc Token mới.");
            }

            var version = !string.IsNullOrWhiteSpace(request?.GraphApiVersion)
                ? request!.GraphApiVersion!.Trim()
                : cfg.GraphApiVersion;
            var pageId = !string.IsNullOrWhiteSpace(request?.PageId)
                ? request!.PageId!.Trim()
                : cfg.PageId;
            var plainToken = !string.IsNullOrWhiteSpace(request?.PageAccessToken)
                ? request!.PageAccessToken!.Trim()
                : FacebookPageTokenProtector.Unprotect(_dataProtectionProvider, cfg.EncryptedPageAccessToken);

            if (string.IsNullOrWhiteSpace(pageId))
            {
                return ServiceResult<VerifyFacebookConnectionResponseDto>.Fail(400, "Chưa nhập Facebook Page ID.");
            }

            if (string.IsNullOrWhiteSpace(plainToken))
            {
                return ServiceResult<VerifyFacebookConnectionResponseDto>.Fail(400, "Chưa có Page Access Token để kiểm tra.");
            }

            var verifyRes = await _graphClient.VerifyPageTokenAsync(version, pageId, plainToken, cancellationToken);
            if (!verifyRes.Success)
            {
                return ServiceResult<VerifyFacebookConnectionResponseDto>.Fail(
                    400,
                    string.IsNullOrWhiteSpace(verifyRes.ErrorSummary)
                        ? "Xác thực Fanpage Facebook thất bại."
                        : verifyRes.ErrorSummary);
            }

            var tokenAutoUpgraded = false;
            var hasChanges = false;
            if (!string.IsNullOrWhiteSpace(verifyRes.ExchangedPageAccessToken) &&
                (isAdmin || (cfg.Id > 0 && string.Equals(cfg.PageId, verifyRes.PageId, StringComparison.Ordinal))))
            {
                cfg.PageId = verifyRes.PageId;
                cfg.GraphApiVersion = version;
                cfg.EncryptedPageAccessToken = FacebookPageTokenProtector.Protect(
                    _dataProtectionProvider,
                    verifyRes.ExchangedPageAccessToken);
                tokenAutoUpgraded = true;
                hasChanges = true;
            }

            // Persist discovered official PageName if verifying saved Page or upgrading Page config
            if (!string.IsNullOrWhiteSpace(verifyRes.PageName) &&
                (tokenAutoUpgraded || (cfg.Id > 0 && string.Equals(cfg.PageId, pageId, StringComparison.Ordinal))))
            {
                cfg.PageName = Truncate(verifyRes.PageName, 128);
                hasChanges = true;
            }

            if (hasChanges)
            {
                cfg.UpdatedAtUtc = DateTime.UtcNow;
                await _context.SaveChangesAsync(cancellationToken);
            }

            var successMessage = tokenAutoUpgraded
                ? $"Phát hiện bạn nhập Mã Người Dùng — hệ thống đã tự quy đổi & lưu Page Access Token cho Fanpage \"{verifyRes.PageName}\" (ID: {verifyRes.PageId})!"
                : (string.IsNullOrWhiteSpace(verifyRes.PageName)
                    ? $"Kết nối thành công tới Fanpage ID {verifyRes.PageId}."
                    : $"Đã kết nối Fanpage \"{verifyRes.PageName}\" (ID: {verifyRes.PageId}).");

            return ServiceResult<VerifyFacebookConnectionResponseDto>.Ok(new VerifyFacebookConnectionResponseDto
            {
                Success = true,
                PageId = verifyRes.PageId,
                PageName = verifyRes.PageName,
                TokenAutoUpgraded = tokenAutoUpgraded,
                Message = successMessage
            });
        }

        public async Task<ServiceResult<GenerateFacebookDraftResponseDto>> GenerateDraftCaptionAsync(
            GenerateFacebookDraftRequestDto request,
            CancellationToken cancellationToken = default)
        {
            if (request == null || request.ProductId <= 0)
            {
                return ServiceResult<GenerateFacebookDraftResponseDto>.Fail(400, "Vui lòng chọn sản phẩm hợp lệ.");
            }

            var product = await _context.Products
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == request.ProductId, cancellationToken);

            if (product == null)
            {
                return ServiceResult<GenerateFacebookDraftResponseDto>.Fail(404, "Không tìm thấy sản phẩm trong kho.");
            }

            var cfg = await GetOrCreateConfigAsNoTrackingAsync(cancellationToken);
            var utcNow = DateTime.UtcNow;
            var earliestExpiry = await ResolveEffectiveExpiryUtcAsync(product, utcNow, cancellationToken);

            var (caption, campaignGoal, usedAi, modelUsed) = await GenerateCaptionCoreAsync(
                product,
                earliestExpiry,
                request.CampaignGoal,
                cfg.DefaultCallToAction,
                utcNow,
                cancellationToken);

            return ServiceResult<GenerateFacebookDraftResponseDto>.Ok(new GenerateFacebookDraftResponseDto
            {
                ProductId = product.Id,
                ProductName = product.Name,
                CampaignGoal = campaignGoal,
                Caption = caption,
                UsedAi = usedAi,
                ModelUsed = modelUsed,
                HasProductImage = !string.IsNullOrWhiteSpace(product.ImageUrl),
                ImageUrl = product.ImageUrl
            });
        }

        public async Task<ServiceResult<PublishFacebookPostResponseDto>> PublishProductPostAsync(
            PublishFacebookPostRequestDto request,
            string actorEmail,
            string actorName,
            CancellationToken cancellationToken = default)
        {
            if (request == null || request.ProductId <= 0)
            {
                return ServiceResult<PublishFacebookPostResponseDto>.Fail(400, "Thiếu thông tin sản phẩm cần đăng bài.");
            }

            var product = await _context.Products
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == request.ProductId, cancellationToken);

            if (product == null)
            {
                return ServiceResult<PublishFacebookPostResponseDto>.Fail(404, "Không tìm thấy sản phẩm để đăng lên Fanpage.");
            }

            var cfg = await GetOrCreateTrackedConfigAsync(cancellationToken);
            var plainToken = FacebookPageTokenProtector.Unprotect(_dataProtectionProvider, cfg.EncryptedPageAccessToken);
            if (string.IsNullOrWhiteSpace(cfg.PageId) || string.IsNullOrWhiteSpace(plainToken))
            {
                return ServiceResult<PublishFacebookPostResponseDto>.Fail(
                    400,
                    "Chưa cấu hình Page ID hoặc Page Access Token Facebook. Vui lòng thiết lập trong Trung tâm Cấu hình AI & Tự động hóa.");
            }

            var utcNow = DateTime.UtcNow;
            var earliestExpiry = await ResolveEffectiveExpiryUtcAsync(product, utcNow, cancellationToken);

            string caption;
            bool usedAi;
            string modelUsed;
            if (!string.IsNullOrWhiteSpace(request.CustomCaption))
            {
                caption = request.CustomCaption.Trim();
                usedAi = false;
                modelUsed = "ManualEdit";
            }
            else
            {
                (caption, _, usedAi, modelUsed) = await GenerateCaptionCoreAsync(
                    product,
                    earliestExpiry,
                    request.CampaignGoal,
                    cfg.DefaultCallToAction,
                    utcNow,
                    cancellationToken);
            }

            var outcome = await ExecutePublishAndLogAsync(
                cfg,
                plainToken,
                product,
                caption,
                request.AttachPhoto,
                triggerType: "ManualAiPost",
                actorEmail: string.IsNullOrWhiteSpace(actorEmail) ? "manager@khoxr.local" : actorEmail,
                actorName: string.IsNullOrWhiteSpace(actorName) ? "Quản lý" : actorName,
                auditAction: "PUBLISH_FACEBOOK_POST",
                utcNow: utcNow,
                markTodayAutoPosted: false,
                todayLocalOverride: null,
                cancellationToken: cancellationToken);

            var responseDto = new PublishFacebookPostResponseDto
            {
                Success = outcome.Success,
                Message = outcome.Message,
                FacebookPostId = outcome.FacebookPostId,
                HasPhoto = outcome.HasPhoto,
                UsedAi = usedAi,
                ModelUsed = modelUsed,
                Caption = caption,
                PublishedAtUtc = outcome.PublishedAtUtc,
                LogId = outcome.LogId
            };

            if (!outcome.Success)
            {
                return ServiceResult<PublishFacebookPostResponseDto>.Fail(502, outcome.Message);
            }

            return ServiceResult<PublishFacebookPostResponseDto>.Ok(responseDto);
        }

        public async Task<bool> RunScheduledAutoPostAsync(
            DateTime? utcNowOverride = null,
            CancellationToken cancellationToken = default)
        {
            var utcNow = utcNowOverride ?? DateTime.UtcNow;
            var preCheck = await _context.FacebookPageConfigs
                .AsNoTracking()
                .OrderBy(c => c.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (!IsAutoPostScheduleDue(preCheck, utcNow, out _))
            {
                return false;
            }

            var connStr = _context.Database.GetConnectionString();
            var published = false;

            await MigrationLockHelper.TryExecuteWithAppLockAsync(
                connStr,
                DistributedLockResource,
                lockTimeoutMs: 2500,
                _logger,
                async () =>
                {
                    var cfg = await _context.FacebookPageConfigs
                        .OrderBy(c => c.Id)
                        .FirstOrDefaultAsync(cancellationToken);

                    if (!IsAutoPostScheduleDue(cfg, utcNow, out var todayLocal))
                    {
                        return;
                    }

                    var plainToken = FacebookPageTokenProtector.Unprotect(
                        _dataProtectionProvider,
                        cfg!.EncryptedPageAccessToken);

                    if (string.IsNullOrWhiteSpace(cfg.PageId) || string.IsNullOrWhiteSpace(plainToken))
                    {
                        return;
                    }

                    // 15-minute cooldown after failure to avoid retrying every 60s tick
                    if (string.Equals(cfg.LastRunStatus, "Failed", StringComparison.OrdinalIgnoreCase) &&
                        cfg.UpdatedAtUtc > utcNow.AddMinutes(-15))
                    {
                        return;
                    }

                    var candidate = await PickAutoPostCandidateAsync(cfg.AutoPostTriggerType, utcNow, cancellationToken);
                    if (candidate == null)
                    {
                        return;
                    }

                    var (caption, _, _, _) = await GenerateCaptionCoreAsync(
                        candidate.Product,
                        candidate.EffectiveExpiryUtc,
                        candidate.CampaignGoal,
                        cfg.DefaultCallToAction,
                        utcNow,
                        cancellationToken);

                    var outcome = await ExecutePublishAndLogAsync(
                        cfg,
                        plainToken,
                        candidate.Product,
                        caption,
                        attachPhoto: true,
                        triggerType: "ScheduledAutoPost",
                        actorEmail: "system@khoxr.local",
                        actorName: "Hệ thống AI Marketing",
                        auditAction: "AUTO_PUBLISH_FACEBOOK_POST",
                        utcNow: utcNow,
                        markTodayAutoPosted: true,
                        todayLocalOverride: todayLocal,
                        cancellationToken: cancellationToken);

                    published = outcome.Success;
                },
                cancellationToken);

            return published;
        }

        public async Task<List<FacebookPostLogDto>> GetLogsAsync(
            int limit = 10,
            CancellationToken cancellationToken = default)
        {
            var safeLimit = Math.Clamp(limit, 1, 100);
            return await _context.FacebookPostLogs
                .AsNoTracking()
                .OrderByDescending(l => l.CreatedAtUtc)
                .ThenByDescending(l => l.Id)
                .Take(safeLimit)
                .Select(l => new FacebookPostLogDto
                {
                    Id = l.Id,
                    ProductId = l.ProductId,
                    ProductName = l.ProductName,
                    TriggerType = l.TriggerType,
                    Caption = l.Caption,
                    HasPhoto = l.HasPhoto,
                    FacebookPostId = l.FacebookPostId,
                    IsSuccess = l.IsSuccess,
                    ErrorSummary = l.ErrorSummary,
                    CreatedByUsername = l.CreatedByUsername,
                    CreatedAtUtc = l.CreatedAtUtc
                })
                .ToListAsync(cancellationToken);
        }

        private async Task<(bool Success, string Message, string? FacebookPostId, bool HasPhoto, DateTime PublishedAtUtc, int? LogId)> ExecutePublishAndLogAsync(
            FacebookPageConfig cfg,
            string plainToken,
            Product product,
            string caption,
            bool attachPhoto,
            string triggerType,
            string actorEmail,
            string actorName,
            string auditAction,
            DateTime utcNow,
            bool markTodayAutoPosted,
            string? todayLocalOverride,
            CancellationToken cancellationToken)
        {
            var tz = AiEmailReportService.ResolveTimeZone(cfg.TimeZoneId);
            var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), tz);
            var todayLocal = todayLocalOverride ?? localNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            var graphResult = await DispatchGraphPublishAsync(
                cfg,
                plainToken,
                product,
                caption,
                attachPhoto,
                cancellationToken);

            // Auto-recover if SQL Server stored a User Access Token instead of a Page Access Token
            if (!graphResult.Success &&
                graphResult.ErrorSummary.Contains("publish_actions", StringComparison.OrdinalIgnoreCase))
            {
                var verifyUpgrade = await _graphClient.VerifyPageTokenAsync(
                    cfg.GraphApiVersion,
                    cfg.PageId,
                    plainToken,
                    cancellationToken);

                if (verifyUpgrade.Success &&
                    !string.IsNullOrWhiteSpace(verifyUpgrade.ExchangedPageAccessToken))
                {
                    var upgradedToken = verifyUpgrade.ExchangedPageAccessToken;
                    cfg.EncryptedPageAccessToken = FacebookPageTokenProtector.Protect(
                        _dataProtectionProvider,
                        upgradedToken);
                    if (!string.IsNullOrWhiteSpace(verifyUpgrade.PageName))
                    {
                        cfg.PageName = Truncate(verifyUpgrade.PageName, 128);
                    }

                    graphResult = await DispatchGraphPublishAsync(
                        cfg,
                        upgradedToken,
                        product,
                        caption,
                        attachPhoto,
                        cancellationToken);
                }
            }

            if (graphResult.Success)
            {
                var log = new FacebookPostLog
                {
                    ProductId = product.Id,
                    ProductName = Truncate(product.Name, 256),
                    TriggerType = triggerType,
                    Caption = caption,
                    HasPhoto = graphResult.UsedPhoto,
                    FacebookPostId = Truncate(graphResult.PostId, 128),
                    IsSuccess = true,
                    ErrorSummary = null,
                    CreatedByUsername = Truncate(actorEmail, 128),
                    CreatedAtUtc = utcNow
                };
                _context.FacebookPostLogs.Add(log);

                if (markTodayAutoPosted)
                {
                    cfg.LastAutoPostDateLocal = todayLocal;
                }

                cfg.LastRunStatus = "Success";
                cfg.LastRunMessage = Truncate(
                    $"Đã đăng \"{product.Name}\" lên Fanpage ({localNow:HH:mm dd/MM}). Post ID: {graphResult.PostId}",
                    512);
                cfg.UpdatedAtUtc = utcNow;

                _auditLogService.AddLog(
                    actorEmail,
                    actorName,
                    auditAction,
                    "FacebookPost",
                    product.Id,
                    $"Đăng Facebook ({triggerType}) sản phẩm {product.Sku} - {product.Name}, HasPhoto={graphResult.UsedPhoto}, PostId={graphResult.PostId}");

                await _context.SaveChangesAsync(cancellationToken);

                return (
                    true,
                    $"Đã đăng bài viết cho \"{product.Name}\" lên Fanpage Facebook thành công!",
                    graphResult.PostId,
                    graphResult.UsedPhoto,
                    utcNow,
                    log.Id);
            }

            var safeError = string.IsNullOrWhiteSpace(graphResult.ErrorSummary)
                ? "Đăng bài lên Fanpage Facebook thất bại."
                : Truncate(graphResult.ErrorSummary, 512)!;

            var failedLog = new FacebookPostLog
            {
                ProductId = product.Id,
                ProductName = Truncate(product.Name, 256),
                TriggerType = triggerType,
                Caption = caption,
                HasPhoto = graphResult.UsedPhoto,
                FacebookPostId = null,
                IsSuccess = false,
                ErrorSummary = safeError,
                CreatedByUsername = Truncate(actorEmail, 128),
                CreatedAtUtc = utcNow
            };
            _context.FacebookPostLogs.Add(failedLog);

            cfg.LastRunStatus = "Failed";
            cfg.LastRunMessage = safeError;
            cfg.UpdatedAtUtc = utcNow;

            _auditLogService.AddLog(
                actorEmail,
                actorName,
                $"{auditAction}_FAILED",
                "FacebookPost",
                product.Id,
                $"Đăng Facebook ({triggerType}) thất bại cho {product.Sku}: {safeError}");

            await _context.SaveChangesAsync(cancellationToken);

            return (false, safeError, null, graphResult.UsedPhoto, utcNow, failedLog.Id);
        }

        private async Task<FacebookGraphPublishResult> DispatchGraphPublishAsync(
            FacebookPageConfig cfg,
            string token,
            Product product,
            string caption,
            bool attachPhoto,
            CancellationToken cancellationToken)
        {
            if (attachPhoto && !string.IsNullOrWhiteSpace(product.ImageUrl))
            {
                await using var openedFile = await _storageProvider.OpenReadAsync(product.ImageUrl, cancellationToken);
                if (openedFile != null)
                {
                    return await _graphClient.PublishPhotoPostAsync(
                        cfg.GraphApiVersion,
                        cfg.PageId,
                        token,
                        caption,
                        openedFile.Stream,
                        openedFile.FileName,
                        openedFile.ContentType,
                        cancellationToken);
                }
            }

            return await _graphClient.PublishFeedPostAsync(
                cfg.GraphApiVersion,
                cfg.PageId,
                token,
                caption,
                cancellationToken);
        }

        private sealed class CandidateProductInfo
        {
            public Product Product { get; init; } = null!;
            public DateTime? EffectiveExpiryUtc { get; init; }
            public string CampaignGoal { get; init; } = string.Empty;
        }

        private async Task<CandidateProductInfo?> PickAutoPostCandidateAsync(
            string triggerType,
            DateTime utcNow,
            CancellationToken cancellationToken)
        {
            var cutoff7Days = utcNow.AddDays(-7);
            var recentlyPostedIds = await _context.FacebookPostLogs
                .AsNoTracking()
                .Where(l => l.ProductId != null &&
                            l.IsSuccess &&
                            l.TriggerType == "ScheduledAutoPost" &&
                            l.CreatedAtUtc >= cutoff7Days)
                .Select(l => l.ProductId!.Value)
                .Distinct()
                .ToListAsync(cancellationToken);

            var normalizedTrigger = NormalizeTriggerType(triggerType) ?? "NearExpiryAndNew";
            var includeNearExpiry = normalizedTrigger is "NearExpiry" or "NearExpiryAndNew";
            var includeNewArrival = normalizedTrigger is "NewArrival" or "NearExpiryAndNew";

            if (includeNearExpiry)
            {
                var todayDate = utcNow.Date;
                var limit30Days = todayDate.AddDays(30);

                // Check earliest expiring active ProductBatches first
                var expiringBatches = await _context.ProductBatches
                    .AsNoTracking()
                    .Include(b => b.Product)
                    .Where(b => b.Quantity > 0 &&
                                b.ExpiryDate != null &&
                                b.ExpiryDate >= todayDate &&
                                b.ExpiryDate <= limit30Days &&
                                b.Product != null &&
                                b.Product.StockQuantity > 0 &&
                                !recentlyPostedIds.Contains(b.ProductId))
                    .OrderBy(b => b.ExpiryDate)
                    .ThenBy(b => b.Id)
                    .Take(5)
                    .ToListAsync(cancellationToken);

                var bestBatch = expiringBatches.FirstOrDefault(b => b.Product != null);
                if (bestBatch?.Product != null)
                {
                    return new CandidateProductInfo
                    {
                        Product = bestBatch.Product,
                        EffectiveExpiryUtc = bestBatch.ExpiryDate,
                        CampaignGoal = "Xả hàng cận hạn & Ưu đãi giá sốc"
                    };
                }

                // Fallback to Product.ExpiryDate when batches are not recorded
                var expiringProducts = await _context.Products
                    .AsNoTracking()
                    .Where(p => p.StockQuantity > 0 &&
                                p.ExpiryDate != null &&
                                p.ExpiryDate >= todayDate &&
                                p.ExpiryDate <= limit30Days &&
                                !recentlyPostedIds.Contains(p.Id))
                    .OrderBy(p => p.ExpiryDate)
                    .ThenByDescending(p => p.StockQuantity)
                    .Take(5)
                    .ToListAsync(cancellationToken);

                var firstExpiringProd = expiringProducts.FirstOrDefault();
                if (firstExpiringProd != null)
                {
                    return new CandidateProductInfo
                    {
                        Product = firstExpiringProd,
                        EffectiveExpiryUtc = firstExpiringProd.ExpiryDate,
                        CampaignGoal = "Xả hàng cận hạn & Ưu đãi giá sốc"
                    };
                }
            }

            if (includeNewArrival)
            {
                var newCutoff = utcNow.AddDays(-3);
                var newProduct = await _context.Products
                    .AsNoTracking()
                    .Where(p => p.StockQuantity > 0 &&
                                p.CreatedAt >= newCutoff &&
                                !recentlyPostedIds.Contains(p.Id))
                    .OrderByDescending(p => p.CreatedAt)
                    .ThenByDescending(p => p.Id)
                    .FirstOrDefaultAsync(cancellationToken);

                if (newProduct != null)
                {
                    return new CandidateProductInfo
                    {
                        Product = newProduct,
                        EffectiveExpiryUtc = await ResolveEffectiveExpiryUtcAsync(newProduct, utcNow, cancellationToken),
                        CampaignGoal = "Giới thiệu hàng mới vừa về kho"
                    };
                }
            }

            return null;
        }

        private async Task<DateTime?> ResolveEffectiveExpiryUtcAsync(
            Product product,
            DateTime utcNow,
            CancellationToken cancellationToken)
        {
            var earliestBatchExpiry = await _context.ProductBatches
                .AsNoTracking()
                .Where(b => b.ProductId == product.Id && b.Quantity > 0 && b.ExpiryDate != null && b.ExpiryDate >= utcNow.Date)
                .OrderBy(b => b.ExpiryDate)
                .Select(b => b.ExpiryDate)
                .FirstOrDefaultAsync(cancellationToken);

            return earliestBatchExpiry ?? product.ExpiryDate;
        }

        private async Task<(string Caption, string CampaignGoal, bool UsedAi, string ModelUsed)> GenerateCaptionCoreAsync(
            Product product,
            DateTime? effectiveExpiryUtc,
            string? requestedGoal,
            string defaultCta,
            DateTime utcNow,
            CancellationToken cancellationToken)
        {
            var remainingDays = effectiveExpiryUtc.HasValue
                ? (int)Math.Ceiling((effectiveExpiryUtc.Value.Date - utcNow.Date).TotalDays)
                : (int?)null;

            var resolvedGoal = !string.IsNullOrWhiteSpace(requestedGoal)
                ? requestedGoal.Trim()
                : (remainingDays.HasValue && remainingDays.Value >= 0 && remainingDays.Value <= 30
                    ? "Xả hàng cận hạn & Ưu đãi giá sốc"
                    : (product.CreatedAt >= utcNow.AddDays(-3)
                        ? "Giới thiệu hàng mới vừa về kho"
                        : "Quảng bá sản phẩm nổi bật & Chốt đơn nhanh"));

            var cta = string.IsNullOrWhiteSpace(defaultCta)
                ? "Inbox ngay hoặc ghé cửa hàng để được tư vấn và giữ hàng!"
                : defaultCta.Trim();

            var viCulture = CultureInfo.GetCultureInfo("vi-VN");
            var priceText = $"{product.Price.ToString("#,##0", viCulture)}đ";
            var categoryName = await _context.Categories
                .AsNoTracking()
                .Where(c => c.Id == product.CategoryId)
                .Select(c => c.Name)
                .FirstOrDefaultAsync(cancellationToken) ?? "Hàng tiêu dùng";

            var systemInstruction =
                "Bạn là Chuyên gia Social Media Marketing & Copywriter bán hàng tại Việt Nam cho cửa hàng KhoXR.\n" +
                "Hãy viết 1 bài đăng bán hàng Facebook bằng tiếng Việt tự nhiên, thu hút tương tác theo cấu trúc:\n" +
                "1. Dòng tiêu đề Hook thật nổi bật (dùng 1-2 emoji phù hợp).\n" +
                "2. Đoạn mô tả ngắn gọn nêu bật công dụng/lợi ích và cảm giác khan hiếm hoặc độ mới của sản phẩm.\n" +
                "3. Ghi chính xác giá bán niêm yết, số lượng hiện có; nếu sản phẩm có thông tin cận hạn sử dụng (<= 30 ngày) thì khéo léo nhấn mạnh ưu đãi xả kho tiết kiệm (vẫn trung thực ngày HSD).\n" +
                "4. Lời kêu gọi hành động (CTA) dựa trên CTA mặc định.\n" +
                "5. Cuối bài kèm 3-5 hashtag tiếng Việt phù hợp.\n" +
                "Tuyệt đối không dùng thẻ HTML, không bịa giá hoặc số lượng khác dữ liệu gốc.";

            var promptSb = new StringBuilder();
            promptSb.AppendLine($"Mục tiêu chiến dịch: {resolvedGoal}");
            promptSb.AppendLine($"Tên sản phẩm: {product.Name}");
            promptSb.AppendLine($"Danh mục: {categoryName}");
            promptSb.AppendLine($"Mã SKU: {product.Sku}");
            promptSb.AppendLine($"Giá bán niêm yết: {priceText}");
            promptSb.AppendLine($"Số lượng tồn sẵn sàng: {product.StockQuantity}");
            if (effectiveExpiryUtc.HasValue)
            {
                promptSb.AppendLine($"Hạn sử dụng gần nhất: {effectiveExpiryUtc.Value:dd/MM/yyyy} (Còn {remainingDays} ngày)");
            }
            if (product.CreatedAt >= utcNow.AddDays(-3))
            {
                promptSb.AppendLine("Trạng thái kho: Hàng vừa nhập mới tinh trong 3 ngày qua");
            }
            promptSb.AppendLine($"CTA mặc định: {cta}");

            var llmResult = await _llmGateway.GenerateAsync(
                systemInstruction,
                promptSb.ToString(),
                maxOutputTokens: 900,
                cancellationToken);

            if (llmResult.Success && !string.IsNullOrWhiteSpace(llmResult.Content))
            {
                var cleaned = llmResult.Content.Trim();
                if (!cleaned.StartsWith("⚠️", StringComparison.Ordinal))
                {
                    return (
                        cleaned,
                        resolvedGoal,
                        true,
                        string.IsNullOrWhiteSpace(llmResult.ModelUsed) ? "LLM" : llmResult.ModelUsed);
                }
            }

            var fallback = BuildFallbackCaption(product, categoryName, priceText, effectiveExpiryUtc, remainingDays, resolvedGoal, cta);
            return (fallback, resolvedGoal, false, "KhoXR-Template-Fallback");
        }

        private static string BuildFallbackCaption(
            Product product,
            string categoryName,
            string priceText,
            DateTime? effectiveExpiryUtc,
            int? remainingDays,
            string campaignGoal,
            string cta)
        {
            var sb = new StringBuilder();
            var isNearExpiry = remainingDays.HasValue && remainingDays.Value <= 30;
            if (isNearExpiry)
            {
                sb.AppendLine($"🔥 [ƯU ĐÃI XẢ KHO GIÁ TỐT] {product.Name.ToUpperInvariant()}");
            }
            else if (campaignGoal.Contains("mới", StringComparison.OrdinalIgnoreCase))
            {
                sb.AppendLine($"✨ [HÀNG MỚI VỀ KỆ] {product.Name}");
            }
            else
            {
                sb.AppendLine($"🛍️ [GỢI Ý HÔM NAY] {product.Name}");
            }

            sb.AppendLine();
            sb.AppendLine($"✅ Danh mục: {categoryName}");
            sb.AppendLine($"💰 Giá bán: {priceText}");
            sb.AppendLine($"📦 Số lượng sẵn tại kho: {product.StockQuantity} sản phẩm");

            if (effectiveExpiryUtc.HasValue)
            {
                if (isNearExpiry && remainingDays!.Value >= 0)
                {
                    sb.AppendLine($"⏳ Lô hàng HSD {effectiveExpiryUtc.Value:dd/MM/yyyy} (còn {remainingDays} ngày) — cơ hội mua giá hời tiết kiệm tối đa!");
                }
                else
                {
                    sb.AppendLine($"🛡️ Hạn sử dụng: {effectiveExpiryUtc.Value:dd/MM/yyyy} — cam kết chính hãng, bảo quản chuẩn.");
                }
            }

            sb.AppendLine();
            sb.AppendLine($"👉 {cta}");
            sb.AppendLine();
            sb.Append("#KhoXR #DealHot #MuaSamThongMinh #HangChinhHang");
            return sb.ToString().Trim();
        }

        private static bool IsAutoPostScheduleDue(
            FacebookPageConfig? cfg,
            DateTime utcNow,
            out string todayLocal)
        {
            todayLocal = string.Empty;
            if (cfg == null || !cfg.IsAutoPostEnabled)
            {
                return false;
            }

            var tz = AiEmailReportService.ResolveTimeZone(cfg.TimeZoneId);
            var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), tz);
            todayLocal = localNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            if (string.Equals(cfg.LastAutoPostDateLocal, todayLocal, StringComparison.Ordinal))
            {
                return false;
            }

            var currentMinutes = (localNow.Hour * 60) + localNow.Minute;
            var scheduledMinutes = (cfg.ScheduleHourLocal * 60) + cfg.ScheduleMinuteLocal;
            return currentMinutes >= scheduledMinutes;
        }

        private static string? NormalizeTriggerType(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return "NearExpiryAndNew";
            }

            return raw.Trim().ToLowerInvariant() switch
            {
                "nearexpiry" => "NearExpiry",
                "newarrival" => "NewArrival",
                "nearexpiryandnew" => "NearExpiryAndNew",
                _ => null
            };
        }

        private async Task<FacebookPageConfig> GetOrCreateConfigAsNoTrackingAsync(CancellationToken cancellationToken)
        {
            var cfg = await _context.FacebookPageConfigs
                .AsNoTracking()
                .OrderBy(c => c.Id)
                .FirstOrDefaultAsync(cancellationToken);

            return cfg ?? CreateDefaultConfig();
        }

        private async Task<FacebookPageConfig> GetOrCreateTrackedConfigAsync(CancellationToken cancellationToken)
        {
            var cfg = await _context.FacebookPageConfigs
                .OrderBy(c => c.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (cfg != null)
            {
                return cfg;
            }

            cfg = CreateDefaultConfig();
            _context.FacebookPageConfigs.Add(cfg);
            return cfg;
        }

        private static FacebookPageConfig CreateDefaultConfig() => new()
        {
            IsAutoPostEnabled = false,
            GraphApiVersion = "v22.0",
            PageId = string.Empty,
            PageName = null,
            EncryptedPageAccessToken = string.Empty,
            AutoPostTriggerType = "NearExpiryAndNew",
            ScheduleHourLocal = 10,
            ScheduleMinuteLocal = 0,
            TimeZoneId = "Asia/Ho_Chi_Minh",
            DefaultCallToAction = "Inbox ngay hoặc ghé cửa hàng để được tư vấn và giữ hàng!",
            IsMessengerBotEnabled = false,
            MessengerOrderHoldMinutes = 120,
            AutoCreateOrderOnCheckoutIntent = true,
            UpdatedAtUtc = DateTime.UtcNow
        };

        private static FacebookPageConfigDto MapToDto(FacebookPageConfig cfg, bool isAdmin) => new()
        {
            Id = cfg.Id,
            IsAutoPostEnabled = cfg.IsAutoPostEnabled,
            GraphApiVersion = cfg.GraphApiVersion,
            PageId = cfg.PageId,
            PageName = cfg.PageName,
            HasPageAccessToken = !string.IsNullOrWhiteSpace(cfg.EncryptedPageAccessToken),
            AutoPostTriggerType = cfg.AutoPostTriggerType,
            ScheduleHourLocal = cfg.ScheduleHourLocal,
            ScheduleMinuteLocal = cfg.ScheduleMinuteLocal,
            TimeZoneId = cfg.TimeZoneId,
            DefaultCallToAction = cfg.DefaultCallToAction,
            LastAutoPostDateLocal = cfg.LastAutoPostDateLocal,
            LastRunStatus = cfg.LastRunStatus,
            LastRunMessage = cfg.LastRunMessage,
            UpdatedAtUtc = cfg.UpdatedAtUtc,
            CanEditPageCredentials = isAdmin,
            IsMessengerBotEnabled = cfg.IsMessengerBotEnabled,
            HasWebhookVerifyToken = !string.IsNullOrWhiteSpace(cfg.EncryptedWebhookVerifyToken),
            HasAppSecret = !string.IsNullOrWhiteSpace(cfg.EncryptedAppSecret),
            MessengerOrderHoldMinutes = cfg.MessengerOrderHoldMinutes,
            AutoCreateOrderOnCheckoutIntent = cfg.AutoCreateOrderOnCheckoutIntent,
            MessengerSalesPolicyNote = cfg.MessengerSalesPolicyNote,
            WebhookPath = "/api/messenger/webhook"
        };

        private static string? Truncate(string? value, int maxLen)
        {
            if (string.IsNullOrEmpty(value))
            {
                return value;
            }

            return value.Length <= maxLen ? value : value[..maxLen];
        }
    }
}
