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
}
