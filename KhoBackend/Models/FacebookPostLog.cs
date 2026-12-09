using System.ComponentModel.DataAnnotations;

namespace KhoBackend.Models
{
    public class FacebookPostLog
    {
        [Key]
        public int Id { get; set; }

        public int? ProductId { get; set; }

        [MaxLength(256)]
        public string? ProductName { get; set; }

        [Required]
        [MaxLength(32)]
        public string TriggerType { get; set; } = "ManualAiPost"; // "ManualAiPost" | "ScheduledAutoPost"

        [Required]
        public string Caption { get; set; } = string.Empty;

        public bool HasPhoto { get; set; }

        [MaxLength(128)]
        public string? FacebookPostId { get; set; }

        public bool IsSuccess { get; set; }

        [MaxLength(512)]
        public string? ErrorSummary { get; set; }

        [MaxLength(128)]
        public string? CreatedByUsername { get; set; }

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    }
}
