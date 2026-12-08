namespace KhoBackend.DTOs.Reports
{
    public class EmailReportConfigDto
    {
        public int Id { get; set; }
        public bool IsEnabled { get; set; }
        public string SmtpHost { get; set; } = "smtp.gmail.com";
        public int SmtpPort { get; set; } = 587;
        public bool UseSsl { get; set; } = true;
        public string SenderEmail { get; set; } = string.Empty;
        public string SenderName { get; set; } = "KhoXR Báo Cáo Tự Động";
        public bool HasAppPassword { get; set; }
        public string RecipientEmails { get; set; } = string.Empty;
        public string ScheduleFrequency { get; set; } = "Daily";
        public int SendHourLocal { get; set; } = 21;
        public int SendMinuteLocal { get; set; }
        public string TimeZoneId { get; set; } = "Asia/Ho_Chi_Minh";
        public bool IncludeAiExecutiveSummary { get; set; } = true;
        public string? LastSentDateLocal { get; set; }
        public DateTime? LastSentAtUtc { get; set; }
        public string? LastRunStatus { get; set; }
        public string? LastRunMessage { get; set; }
        public DateTime UpdatedAtUtc { get; set; }
        public bool CanEditSmtpCredentials { get; set; }
    }

    public class UpdateEmailReportConfigRequestDto
    {
        public bool? IsEnabled { get; set; }
        public string? SmtpHost { get; set; }
        public int? SmtpPort { get; set; }
        public bool? UseSsl { get; set; }
        public string? SenderEmail { get; set; }
        public string? SenderName { get; set; }
        public string? AppPassword { get; set; }
        public string? RecipientEmails { get; set; }
        public string? ScheduleFrequency { get; set; }
        public int? SendHourLocal { get; set; }
        public int? SendMinuteLocal { get; set; }
        public string? TimeZoneId { get; set; }
        public bool? IncludeAiExecutiveSummary { get; set; }
    }

    public class SendEmailReportNowRequestDto
    {
        public string? OverrideRecipientEmails { get; set; }
    }

    public class SendEmailReportNowResponseDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string Recipients { get; set; } = string.Empty;
        public bool UsedAiSummary { get; set; }
        public string ModelUsed { get; set; } = string.Empty;
        public DateTime SentAtUtc { get; set; }
        public int? LogId { get; set; }
    }

    public class EmailReportLogDto
    {
        public int Id { get; set; }
        public string TriggerType { get; set; } = string.Empty;
        public string Recipients { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public bool UsedAiSummary { get; set; }
        public bool IsSuccess { get; set; }
        public string? ErrorSummary { get; set; }
        public DateTime CreatedAtUtc { get; set; }
    }
}
