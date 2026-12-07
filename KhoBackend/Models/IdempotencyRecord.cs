using System.ComponentModel.DataAnnotations;

namespace KhoBackend.Models
{
    public class IdempotencyRecord
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(100)]
        public string IdempotencyKey { get; set; } = string.Empty;

        public int UserId { get; set; }

        [Required]
        [MaxLength(16)]
        public string RequestMethod { get; set; } = string.Empty;

        [Required]
        [MaxLength(256)]
        public string RequestPath { get; set; } = string.Empty;

        [Required]
        [MaxLength(128)]
        public string RequestPayloadHash { get; set; } = string.Empty;

        public int? StatusCode { get; set; }

        public string? ResponseBody { get; set; }

        public bool IsCompleted { get; set; }

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public DateTime ExpiresAtUtc { get; set; }
    }
}
