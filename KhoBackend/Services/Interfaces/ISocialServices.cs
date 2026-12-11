using KhoBackend.DTOs.Common;
using KhoBackend.DTOs.Social;

namespace KhoBackend.Services.Interfaces
{
    public sealed class FacebookGraphVerifyResult
    {
        public bool Success { get; init; }
        public string PageId { get; init; } = string.Empty;
        public string PageName { get; init; } = string.Empty;
        public string ErrorSummary { get; init; } = string.Empty;
        public string? ExchangedPageAccessToken { get; init; }
    }

    public sealed class FacebookGraphPublishResult
    {
        public bool Success { get; init; }
        public string PostId { get; init; } = string.Empty;
        public bool UsedPhoto { get; init; }
        public string ErrorSummary { get; init; } = string.Empty;
    }

    public sealed class FacebookMessengerSendResult
    {
        public bool Success { get; init; }
        public string? FirstMessageId { get; init; }
        public int ChunksSent { get; init; }
        public string ErrorSummary { get; init; } = string.Empty;
    }

    public sealed class FacebookMessengerProfile
    {
        public string FirstName { get; init; } = string.Empty;
        public string LastName { get; init; } = string.Empty;

        public string FullName
        {
            get
            {
                var full = $"{FirstName} {LastName}".Trim();
                return full;
            }
        }
    }

    public interface IFacebookGraphClient
    {
        Task<FacebookGraphVerifyResult> VerifyPageTokenAsync(
            string graphApiVersion,
            string pageId,
            string pageAccessToken,
            CancellationToken cancellationToken = default);

        Task<FacebookGraphPublishResult> PublishPhotoPostAsync(
            string graphApiVersion,
            string pageId,
            string pageAccessToken,
            string caption,
            Stream imageStream,
            string fileName,
            string contentType,
            CancellationToken cancellationToken = default);

        Task<FacebookGraphPublishResult> PublishFeedPostAsync(
            string graphApiVersion,
            string pageId,
            string pageAccessToken,
            string caption,
            CancellationToken cancellationToken = default);

        Task<FacebookMessengerSendResult> SendMessengerTextAsync(
            string graphApiVersion,
            string pageId,
            string pageAccessToken,
            string recipientPsid,
            string text,
            CancellationToken cancellationToken = default);

        Task<FacebookMessengerProfile?> GetMessengerUserProfileAsync(
            string graphApiVersion,
            string pageAccessToken,
            string psid,
            CancellationToken cancellationToken = default);
    }

    public interface IAiFacebookPostService
    {
        Task<FacebookPageConfigDto> GetConfigAsync(
            bool isAdmin,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<FacebookPageConfigDto>> UpdateConfigAsync(
            UpdateFacebookPageConfigRequestDto request,
            string actorEmail,
            string actorName,
            bool isAdmin,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<VerifyFacebookConnectionResponseDto>> VerifyConnectionAsync(
            VerifyFacebookConnectionRequestDto? request,
            bool isAdmin,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<GenerateFacebookDraftResponseDto>> GenerateDraftCaptionAsync(
            GenerateFacebookDraftRequestDto request,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<PublishFacebookPostResponseDto>> PublishProductPostAsync(
            PublishFacebookPostRequestDto request,
            string actorEmail,
            string actorName,
            CancellationToken cancellationToken = default);

        Task<bool> RunScheduledAutoPostAsync(
            DateTime? utcNowOverride = null,
            CancellationToken cancellationToken = default);

        Task<List<FacebookPostLogDto>> GetLogsAsync(
            int limit = 10,
            CancellationToken cancellationToken = default);
    }

    public interface IMessengerSalesService
    {
        Task<bool> VerifyWebhookChallengeAsync(
            string? mode,
            string? verifyToken,
            CancellationToken cancellationToken = default);

        Task<bool> ValidateSignatureAsync(
            string? signatureHeader,
            byte[] rawBody,
            CancellationToken cancellationToken = default);

        Task<SimulateMessengerResponseDto> HandleIncomingMessageAsync(
            string senderPsid,
            string? facebookMid,
            string text,
            bool isEcho,
            string? echoAppId,
            bool sendToFacebook,
            string? senderNameOverride = null,
            bool bypassBotEnabledCheck = false,
            CancellationToken cancellationToken = default);

        Task<List<MessengerConversationDto>> GetConversationsAsync(
            int limit = 20,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<List<MessengerMessageLogDto>>> GetConversationMessagesAsync(
            int conversationId,
            int limit = 50,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<ToggleMessengerBotResponseDto>> ToggleBotForConversationAsync(
            int conversationId,
            bool? isPaused,
            string actorEmail,
            string actorName,
            CancellationToken cancellationToken = default);
    }
}
