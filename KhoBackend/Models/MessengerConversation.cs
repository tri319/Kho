using System.ComponentModel.DataAnnotations;

namespace KhoBackend.Models
{
    public class MessengerConversation
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(64)]
        public string SenderPsid { get; set; } = string.Empty;

        [MaxLength(128)]
        public string? SenderName { get; set; }

        public int? LinkedCustomerId { get; set; }

        public bool IsBotPausedForHuman { get; set; } = false;

        public int? LastOrderId { get; set; }

        public DateTime LastMessageAtUtc { get; set; } = DateTime.UtcNow;

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public ICollection<MessengerMessageLog> Messages { get; set; } = new List<MessengerMessageLog>();
    }
}
