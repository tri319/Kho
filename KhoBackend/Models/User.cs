using System.ComponentModel.DataAnnotations;

namespace KhoBackend.Models
{
    public class User
    {
        [Key]
        public int Id { get; set; }
        
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;
        
        [Required]
        public string Name { get; set; } = string.Empty;
        
        [Required]
        public string Role { get; set; } = "Employee"; // "Admin" or "Employee"
        
        public string? PictureUrl { get; set; }

        public string? PasswordHash { get; set; }

        public bool IsActive { get; set; } = true;

        public int FailedLoginCount { get; set; } = 0;

        public DateTime? LockoutEndUtc { get; set; }

        public int TokenVersion { get; set; } = 1;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
