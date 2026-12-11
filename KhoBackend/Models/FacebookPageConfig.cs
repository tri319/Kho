using System.ComponentModel.DataAnnotations;

namespace KhoBackend.Models
{
    public class FacebookPageConfig
    {
        [Key]
        public int Id { get; set; }

        public bool IsAutoPostEnabled { get; set; } = false;

        [Required]
        [MaxLength(16)]
        public string GraphApiVersion { get; set; } = "v22.0";

        [MaxLength(64)]
        public string PageId { get; set; } = string.Empty;

        [MaxLength(128)]
        public string? PageName { get; set; }

        public string EncryptedPageAccessToken { get; set; } = string.Empty;

        [Required]
        [MaxLength(32)]
        public string AutoPostTriggerType { get; set; } = "NearExpiryAndNew"; // "NearExpiry" | "NewArrival" | "NearExpiryAndNew"

        public int ScheduleHourLocal { get; set; } = 10;

        public int ScheduleMinuteLocal { get; set; } = 0;

        [Required]
        [MaxLength(64)]
        public string TimeZoneId { get; set; } = "Asia/Ho_Chi_Minh";

        [MaxLength(256)]
        public string DefaultCallToAction { get; set; } = "Inbox ngay hoặc ghé cửa hàng để được tư vấn và giữ hàng!";

        [MaxLength(16)]
        public string? LastAutoPostDateLocal { get; set; }

        [MaxLength(32)]
        public string? LastRunStatus { get; set; }

        [MaxLength(512)]
        public string? LastRunMessage { get; set; }

        public bool IsMessengerBotEnabled { get; set; } = false;

        public string? EncryptedWebhookVerifyToken { get; set; }

        public string? EncryptedAppSecret { get; set; }

        public int MessengerOrderHoldMinutes { get; set; } = 120;

        public bool AutoCreateOrderOnCheckoutIntent { get; set; } = true;

        [MaxLength(512)]
        public string? MessengerSalesPolicyNote { get; set; }

        public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    }
}
