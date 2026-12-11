using System.ComponentModel.DataAnnotations;

namespace KhoBackend.Models
{
    public class MessengerMessageLog
    {
        [Key]
        public int Id { get; set; }

        public int ConversationId { get; set; }

        [MaxLength(128)]
        public string? FacebookMid { get; set; }

        [Required]
        [MaxLength(24)]
        public string Direction { get; set; } = "Inbound"; // "Inbound" | "OutboundAi" | "OutboundHumanEcho"

        [Required]
        public string MessageText { get; set; } = string.Empty;

        [MaxLength(32)]
        public string? DetectedIntent { get; set; }

        public int? CreatedOrderId { get; set; }

        public bool IsSuccess { get; set; } = true;

        [MaxLength(512)]
        public string? ErrorSummary { get; set; }

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public MessengerConversation? Conversation { get; set; }
    }
}
