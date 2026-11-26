using System.ComponentModel.DataAnnotations;

namespace KhoBackend.Models
{
    public class AuditLog
    {
        [Key]
        public int Id { get; set; }

        [MaxLength(150)]
        public string ActorEmail { get; set; } = string.Empty;

        [MaxLength(150)]
        public string ActorName { get; set; } = string.Empty;

        [Required]
        [MaxLength(80)]
        public string Action { get; set; } = string.Empty;

        [MaxLength(80)]
        public string EntityType { get; set; } = string.Empty;

        public int? EntityId { get; set; }

        public string Details { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
