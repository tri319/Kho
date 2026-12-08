using System.ComponentModel.DataAnnotations;

namespace KhoBackend.Models
{
    public class EmailReportLog
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(32)]
        public string TriggerType { get; set; } = "Scheduled"; // "Scheduled" | "ManualTest"

        [Required]
        [MaxLength(1000)]
        public string Recipients { get; set; } = string.Empty;

        [Required]
        [MaxLength(256)]
        public string Subject { get; set; } = string.Empty;

        public bool UsedAiSummary { get; set; }

        public bool IsSuccess { get; set; }

        [MaxLength(512)]
        public string? ErrorSummary { get; set; }

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    }
}
