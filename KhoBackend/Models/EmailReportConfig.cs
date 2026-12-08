using System.ComponentModel.DataAnnotations;

namespace KhoBackend.Models
{
    public class EmailReportConfig
    {
        [Key]
        public int Id { get; set; }

        public bool IsEnabled { get; set; } = false;

        [Required]
        [MaxLength(128)]
        public string SmtpHost { get; set; } = "smtp.gmail.com";

        public int SmtpPort { get; set; } = 587;

        public bool UseSsl { get; set; } = true;

        [MaxLength(256)]
        public string SenderEmail { get; set; } = string.Empty;

        [Required]
        [MaxLength(128)]
        public string SenderName { get; set; } = "KhoXR Báo Cáo Tự Động";

        public string EncryptedAppPassword { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string RecipientEmails { get; set; } = string.Empty;

        [Required]
        [MaxLength(32)]
        public string ScheduleFrequency { get; set; } = "Daily";

        public int SendHourLocal { get; set; } = 21;

        public int SendMinuteLocal { get; set; } = 0;

        [Required]
        [MaxLength(64)]
        public string TimeZoneId { get; set; } = "Asia/Ho_Chi_Minh";

        public bool IncludeAiExecutiveSummary { get; set; } = true;

        [MaxLength(16)]
        public string? LastSentDateLocal { get; set; }

        public DateTime? LastSentAtUtc { get; set; }

        [MaxLength(32)]
        public string? LastRunStatus { get; set; }

        [MaxLength(512)]
        public string? LastRunMessage { get; set; }

        public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    }
}
