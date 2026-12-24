using System.ComponentModel.DataAnnotations;

namespace KhoBackend.Models
{
    public class MessengerWebhookEvent
    {
        [Key]
        public long Id { get; set; }

        [Required]
        [MaxLength(64)]
        public string SenderPsid { get; set; } = string.Empty;

        [MaxLength(128)]
        public string? FacebookMid { get; set; }

        [Required]
        public string MessageText { get; set; } = string.Empty;

        public bool IsEcho { get; set; }

        [MaxLength(64)]
        public string? EchoAppId { get; set; }

        [Required]
        [MaxLength(16)]
        public string Status { get; set; } = "Pending"; // "Pending" | "Processing" | "Completed" | "Failed"

        public int AttemptCount { get; set; }

        public int MaxAttempts { get; set; } = 5;

        public DateTime NextAttemptAtUtc { get; set; } = DateTime.UtcNow;

        public DateTime? LockedAtUtc { get; set; }

        [MaxLength(512)]
        public string? LastError { get; set; }

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public DateTime? ProcessedAtUtc { get; set; }
    }
}
