using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace KhoBackend.Models
{
    public class RefreshToken
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int UserId { get; set; }

        [ForeignKey(nameof(UserId))]
        public User? User { get; set; }

        /// <summary>
        /// SHA-256 hex lowercase hash of the opaque refresh token (raw token is never persisted).
        /// </summary>
        [Required]
        [MaxLength(128)]
        public string TokenHash { get; set; } = string.Empty;

        [Required]
        [MaxLength(64)]
        public string FamilyId { get; set; } = string.Empty;

        [MaxLength(128)]
        public string? ReplacedByTokenHash { get; set; }

        [MaxLength(256)]
        public string? DeviceInfo { get; set; }

        [MaxLength(64)]
        public string? CreatedByIp { get; set; }

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public DateTime ExpiresAtUtc { get; set; }

        public DateTime? RevokedAtUtc { get; set; }

        [MaxLength(128)]
        public string? RevokeReason { get; set; }
    }
}
