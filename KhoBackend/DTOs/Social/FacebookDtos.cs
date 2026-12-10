namespace KhoBackend.DTOs.Social
{
    public class FacebookPageConfigDto
    {
        public int Id { get; set; }
        public bool IsAutoPostEnabled { get; set; }
        public string GraphApiVersion { get; set; } = "v22.0";
        public string PageId { get; set; } = string.Empty;
        public string? PageName { get; set; }
        public bool HasPageAccessToken { get; set; }
        public string AutoPostTriggerType { get; set; } = "NearExpiryAndNew";
        public int ScheduleHourLocal { get; set; } = 10;
        public int ScheduleMinuteLocal { get; set; } = 0;
        public string TimeZoneId { get; set; } = "Asia/Ho_Chi_Minh";
        public string DefaultCallToAction { get; set; } = "Inbox ngay hoặc ghé cửa hàng để được tư vấn và giữ hàng!";
        public string? LastAutoPostDateLocal { get; set; }
        public string? LastRunStatus { get; set; }
        public string? LastRunMessage { get; set; }
        public DateTime UpdatedAtUtc { get; set; }
        public bool CanEditPageCredentials { get; set; }
    }

    public class UpdateFacebookPageConfigRequestDto
    {
        public bool? IsAutoPostEnabled { get; set; }
        public string? GraphApiVersion { get; set; }
        public string? PageId { get; set; }
        public string? PageName { get; set; }
        public string? PageAccessToken { get; set; }
        public string? AutoPostTriggerType { get; set; }
        public int? ScheduleHourLocal { get; set; }
        public int? ScheduleMinuteLocal { get; set; }
        public string? TimeZoneId { get; set; }
        public string? DefaultCallToAction { get; set; }
    }

    public class VerifyFacebookConnectionRequestDto
    {
        public string? GraphApiVersion { get; set; }
        public string? PageId { get; set; }
        public string? PageAccessToken { get; set; }
    }

    public class VerifyFacebookConnectionResponseDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public string PageId { get; set; } = string.Empty;
        public string PageName { get; set; } = string.Empty;
        public bool TokenAutoUpgraded { get; set; }
    }

    public class GenerateFacebookDraftRequestDto
    {
        public int ProductId { get; set; }
        public string? CampaignGoal { get; set; }
    }

    public class GenerateFacebookDraftResponseDto
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string CampaignGoal { get; set; } = string.Empty;
        public string Caption { get; set; } = string.Empty;
        public bool UsedAi { get; set; }
        public string ModelUsed { get; set; } = string.Empty;
        public bool HasProductImage { get; set; }
        public string? ImageUrl { get; set; }
    }

    public class PublishFacebookPostRequestDto
    {
        public int ProductId { get; set; }
        public string? CustomCaption { get; set; }
        public bool AttachPhoto { get; set; } = true;
        public string? CampaignGoal { get; set; }
    }

    public class PublishFacebookPostResponseDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public string? FacebookPostId { get; set; }
        public bool HasPhoto { get; set; }
        public bool UsedAi { get; set; }
        public string ModelUsed { get; set; } = string.Empty;
        public string Caption { get; set; } = string.Empty;
        public DateTime PublishedAtUtc { get; set; }
        public int? LogId { get; set; }
    }

    public class FacebookPostLogDto
    {
        public int Id { get; set; }
        public int? ProductId { get; set; }
        public string? ProductName { get; set; }
        public string TriggerType { get; set; } = string.Empty;
        public string Caption { get; set; } = string.Empty;
        public bool HasPhoto { get; set; }
        public string? FacebookPostId { get; set; }
        public bool IsSuccess { get; set; }
        public string? ErrorSummary { get; set; }
        public string? CreatedByUsername { get; set; }
        public DateTime CreatedAtUtc { get; set; }
    }
}
