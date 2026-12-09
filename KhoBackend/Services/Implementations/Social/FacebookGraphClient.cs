using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using KhoBackend.Services.Interfaces;

namespace KhoBackend.Services.Implementations.Social
{
    public partial class FacebookGraphClient : IFacebookGraphClient
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<FacebookGraphClient> _logger;

        [GeneratedRegex(@"^v\d{1,3}(\.\d{1,2})?$", RegexOptions.Compiled)]
        private static partial Regex VersionRegex();

        [GeneratedRegex(@"^[a-zA-Z0-9._\-]{1,64}$", RegexOptions.Compiled)]
        private static partial Regex PageIdRegex();

        public FacebookGraphClient(
            IHttpClientFactory httpClientFactory,
            ILogger<FacebookGraphClient> logger)
        {
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        public async Task<FacebookGraphVerifyResult> VerifyPageTokenAsync(
            string graphApiVersion,
            string pageId,
            string pageAccessToken,
            CancellationToken cancellationToken = default)
        {
            var version = NormalizeVersion(graphApiVersion);
            var cleanPageId = (pageId ?? string.Empty).Trim();
            var cleanToken = (pageAccessToken ?? string.Empty).Trim();

            if (!PageIdRegex().IsMatch(cleanPageId))
            {
                return new FacebookGraphVerifyResult
                {
                    Success = false,
                    ErrorSummary = "Page ID Facebook không hợp lệ."
                };
            }

            if (string.IsNullOrWhiteSpace(cleanToken))
            {
                return new FacebookGraphVerifyResult
                {
                    Success = false,
                    ErrorSummary = "Thiếu Page Access Token Facebook."
                };
            }

            var endpoint =
                $"https://graph.facebook.com/{version}/{Uri.EscapeDataString(cleanPageId)}" +
                $"?fields=id,name&access_token={Uri.EscapeDataString(cleanToken)}";

            try
            {
                var client = _httpClientFactory.CreateClient("FacebookGraph");
                using var response = await client.GetAsync(endpoint, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    var errMsg = ExtractGraphError(body, cleanToken, (int)response.StatusCode);
                    return new FacebookGraphVerifyResult
                    {
                        Success = false,
                        ErrorSummary = errMsg
                    };
                }

                using var doc = JsonDocument.Parse(body);
                var root = doc.RootElement;
                var resolvedId = root.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? cleanPageId : cleanPageId;
                var resolvedName = root.TryGetProperty("name", out var nameEl) ? nameEl.GetString() ?? string.Empty : string.Empty;

                return new FacebookGraphVerifyResult
                {
                    Success = true,
                    PageId = resolvedId,
                    PageName = resolvedName
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Meta Graph API verify-connection failed for Page {PageId}.", cleanPageId);
                return new FacebookGraphVerifyResult
                {
                    Success = false,
                    ErrorSummary = "Không thể kết nối tới Meta Graph API để xác thực Fanpage."
                };
            }
        }

        public async Task<FacebookGraphPublishResult> PublishPhotoPostAsync(
            string graphApiVersion,
            string pageId,
            string pageAccessToken,
            string caption,
            Stream imageStream,
            string fileName,
            string contentType,
            CancellationToken cancellationToken = default)
        {
            var version = NormalizeVersion(graphApiVersion);
            var cleanPageId = (pageId ?? string.Empty).Trim();
            var cleanToken = (pageAccessToken ?? string.Empty).Trim();

            if (!PageIdRegex().IsMatch(cleanPageId) || string.IsNullOrWhiteSpace(cleanToken))
            {
                return new FacebookGraphPublishResult
                {
                    Success = false,
                    UsedPhoto = true,
                    ErrorSummary = "Page ID hoặc Page Access Token không hợp lệ."
                };
            }

            if (imageStream.CanSeek)
            {
                imageStream.Position = 0;
            }

            var endpoint = $"https://graph.facebook.com/{version}/{Uri.EscapeDataString(cleanPageId)}/photos";
            try
            {
                using var form = new MultipartFormDataContent();

                var streamContent = new StreamContent(imageStream);
                streamContent.Headers.ContentType = MediaTypeHeaderValue.Parse(
                    string.IsNullOrWhiteSpace(contentType) ? "image/jpeg" : contentType);

                var safeFileName = string.IsNullOrWhiteSpace(fileName) ? "product.jpg" : Path.GetFileName(fileName);
                form.Add(streamContent, "source", safeFileName);
                form.Add(new StringContent(caption ?? string.Empty, Encoding.UTF8), "caption");
                form.Add(new StringContent(cleanToken, Encoding.UTF8), "access_token");

                var client = _httpClientFactory.CreateClient("FacebookGraph");
                using var response = await client.PostAsync(endpoint, form, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    return new FacebookGraphPublishResult
                    {
                        Success = false,
                        UsedPhoto = true,
                        ErrorSummary = ExtractGraphError(body, cleanToken, (int)response.StatusCode)
                    };
                }

                var postId = ExtractPostId(body);
                return new FacebookGraphPublishResult
                {
                    Success = true,
                    PostId = postId,
                    UsedPhoto = true
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Meta Graph API /photos failed for Page {PageId}.", cleanPageId);
                return new FacebookGraphPublishResult
                {
                    Success = false,
                    UsedPhoto = true,
                    ErrorSummary = "Không thể đăng bài kèm ảnh lên Meta Graph API."
                };
            }
        }

        public async Task<FacebookGraphPublishResult> PublishFeedPostAsync(
            string graphApiVersion,
            string pageId,
            string pageAccessToken,
            string caption,
            CancellationToken cancellationToken = default)
        {
            var version = NormalizeVersion(graphApiVersion);
            var cleanPageId = (pageId ?? string.Empty).Trim();
            var cleanToken = (pageAccessToken ?? string.Empty).Trim();

            if (!PageIdRegex().IsMatch(cleanPageId) || string.IsNullOrWhiteSpace(cleanToken))
            {
                return new FacebookGraphPublishResult
                {
                    Success = false,
                    UsedPhoto = false,
                    ErrorSummary = "Page ID hoặc Page Access Token không hợp lệ."
                };
            }

            var endpoint = $"https://graph.facebook.com/{version}/{Uri.EscapeDataString(cleanPageId)}/feed";
            try
            {
                using var form = new FormUrlEncodedContent(new[]
                {
                    new KeyValuePair<string, string>("message", caption ?? string.Empty),
                    new KeyValuePair<string, string>("access_token", cleanToken)
                });

                var client = _httpClientFactory.CreateClient("FacebookGraph");
                using var response = await client.PostAsync(endpoint, form, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    return new FacebookGraphPublishResult
                    {
                        Success = false,
                        UsedPhoto = false,
                        ErrorSummary = ExtractGraphError(body, cleanToken, (int)response.StatusCode)
                    };
                }

                var postId = ExtractPostId(body);
                return new FacebookGraphPublishResult
                {
                    Success = true,
                    PostId = postId,
                    UsedPhoto = false
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Meta Graph API /feed failed for Page {PageId}.", cleanPageId);
                return new FacebookGraphPublishResult
                {
                    Success = false,
                    UsedPhoto = false,
                    ErrorSummary = "Không thể đăng bài viết lên Meta Graph API."
                };
            }
        }

        private static string NormalizeVersion(string? raw)
        {
            var v = (raw ?? "v22.0").Trim();
            return VersionRegex().IsMatch(v) ? v : "v22.0";
        }

        private static string ExtractPostId(string jsonBody)
        {
            if (string.IsNullOrWhiteSpace(jsonBody))
            {
                return string.Empty;
            }

            try
            {
                using var doc = JsonDocument.Parse(jsonBody);
                var root = doc.RootElement;
                if (root.TryGetProperty("post_id", out var postIdEl) && postIdEl.ValueKind == JsonValueKind.String)
                {
                    return postIdEl.GetString() ?? string.Empty;
                }
                if (root.TryGetProperty("id", out var idEl) && idEl.ValueKind == JsonValueKind.String)
                {
                    return idEl.GetString() ?? string.Empty;
                }
            }
            catch
            {
                // Ignore malformed JSON body
            }

            return string.Empty;
        }

        private static string ExtractGraphError(string jsonBody, string sensitiveToken, int statusCode)
        {
            if (!string.IsNullOrWhiteSpace(jsonBody))
            {
                try
                {
                    using var doc = JsonDocument.Parse(jsonBody);
                    if (doc.RootElement.TryGetProperty("error", out var errorObj) &&
                        errorObj.TryGetProperty("message", out var msgEl))
                    {
                        var rawMsg = msgEl.GetString() ?? string.Empty;
                        if (!string.IsNullOrEmpty(sensitiveToken))
                        {
                            rawMsg = rawMsg.Replace(sensitiveToken, "***", StringComparison.Ordinal);
                        }

                        var codePrefix = errorObj.TryGetProperty("code", out var codeEl)
                            ? $"Meta Graph ({codeEl}): "
                            : $"Meta Graph HTTP {statusCode}: ";

                        var combined = $"{codePrefix}{rawMsg}".Trim();
                        return combined.Length > 450 ? combined[..450] : combined;
                    }
                }
                catch
                {
                    // Fallback below
                }
            }

            return $"Meta Graph API trả về lỗi HTTP {statusCode}.";
        }
    }
}
