using KhoBackend.DTOs.Common;
using KhoBackend.DTOs.Reports;

namespace KhoBackend.Services.Interfaces
{
    public sealed class EmailSendMessage
    {
        public string SmtpHost { get; init; } = "smtp.gmail.com";
        public int SmtpPort { get; init; } = 587;
        public bool UseSsl { get; init; } = true;
        public string SenderEmail { get; init; } = string.Empty;
        public string SenderName { get; init; } = "KhoXR Báo Cáo Tự Động";
        public string AppPassword { get; init; } = string.Empty;
        public IReadOnlyList<string> Recipients { get; init; } = Array.Empty<string>();
        public string Subject { get; init; } = string.Empty;
        public string HtmlBody { get; init; } = string.Empty;
    }

    public interface IEmailSenderService
    {
        Task SendHtmlEmailAsync(EmailSendMessage message, CancellationToken cancellationToken = default);
    }

    public interface IAiEmailReportService
    {
        Task<EmailReportConfigDto> GetConfigAsync(bool isAdmin, CancellationToken cancellationToken = default);

        Task<ServiceResult<EmailReportConfigDto>> UpdateConfigAsync(
            UpdateEmailReportConfigRequestDto request,
            string actorEmail,
            string actorName,
            bool isAdmin,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<SendEmailReportNowResponseDto>> SendReportNowAsync(
            SendEmailReportNowRequestDto? request,
            string actorEmail,
            string actorName,
            CancellationToken cancellationToken = default,
            bool isAdmin = true);

        Task<bool> ProcessScheduledReportIfDueAsync(
            DateTime? utcNowOverride = null,
            CancellationToken cancellationToken = default);

        Task<List<EmailReportLogDto>> GetLogsAsync(
            int limit = 20,
            CancellationToken cancellationToken = default);
    }
}
