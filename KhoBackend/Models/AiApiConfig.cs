using System.ComponentModel.DataAnnotations;

namespace KhoBackend.Models
{
    public class AiApiConfig
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(50)]
        public string ProviderName { get; set; } = "Gemini";

        [Required]
        public string ApiKey { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string ModelName { get; set; } = "gemini-3.5-flash";

        public bool IsEnabled { get; set; } = true;

        public string? SystemPrompt { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        [MaxLength(150)]
        public string? UpdatedBy { get; set; }
    }
}
