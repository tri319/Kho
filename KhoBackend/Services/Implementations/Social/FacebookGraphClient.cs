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
                $"https://graph.facebook.com/{version}/{Uri.EscapeDataString(cleanPageId)}?fields=id,name";

            try
            {
                var client = _httpClientFactory.CreateClient("FacebookGraph");
                using var req = new HttpRequestMessage(HttpMethod.Get, endpoint);
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", cleanToken);
                using var response = await client.SendAsync(req, cancellationToken);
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

                // Detect whether the caller supplied a User Access Token instead of a Page Access Token.
                // For a Page Access Token, /me returns id == PageId; for a User Access Token, /me returns the User ID.
                string? exchangedPageToken = null;
                var meEndpoint =
                    $"https://graph.facebook.com/{version}/me?fields=id,name";

                using var meReq = new HttpRequestMessage(HttpMethod.Get, meEndpoint);
                meReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", cleanToken);
                using var meResp = await client.SendAsync(meReq, cancellationToken);
                if (meResp.IsSuccessStatusCode)
                {
                    var meBody = await meResp.Content.ReadAsStringAsync(cancellationToken);
                    using var meDoc = JsonDocument.Parse(meBody);
                    var meId = meDoc.RootElement.TryGetProperty("id", out var meIdEl)
                        ? meIdEl.GetString()
                        : null;

                    if (!string.IsNullOrWhiteSpace(meId) &&
                        !string.Equals(meId, resolvedId, StringComparison.OrdinalIgnoreCase))
                    {
                        var exchange = await TryExchangeUserTokenForPageTokenAsync(
                            client,
                            version,
                            resolvedId,
                            cleanToken,
                            cancellationToken);

                        if (!exchange.Success || string.IsNullOrWhiteSpace(exchange.PageAccessToken))
                        {
                            return new FacebookGraphVerifyResult
                            {
                                Success = false,
                                PageId = resolvedId,
                                PageName = resolvedName,
                                ErrorSummary = exchange.ErrorSummary
                            };
                        }

                        exchangedPageToken = exchange.PageAccessToken;
                        if (!string.IsNullOrWhiteSpace(exchange.PageName))
                        {
                            resolvedName = exchange.PageName;
                        }
                    }
                }

                return new FacebookGraphVerifyResult
                {
                    Success = true,
                    PageId = resolvedId,
                    PageName = resolvedName,
                    ExchangedPageAccessToken = exchangedPageToken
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

        public async Task<FacebookMessengerSendResult> SendMessengerTextAsync(
            string graphApiVersion,
            string pageId,
            string pageAccessToken,
            string recipientPsid,
            string text,
            CancellationToken cancellationToken = default)
        {
            var version = NormalizeVersion(graphApiVersion);
            var cleanPageId = (pageId ?? string.Empty).Trim();
            var cleanToken = (pageAccessToken ?? string.Empty).Trim();
            var cleanPsid = (recipientPsid ?? string.Empty).Trim();

            if (!PageIdRegex().IsMatch(cleanPageId) ||
                !PageIdRegex().IsMatch(cleanPsid) ||
                string.IsNullOrWhiteSpace(cleanToken))
            {
                return new FacebookMessengerSendResult
                {
                    Success = false,
                    ErrorSummary = "Page ID, PSID người nhận hoặc Page Access Token không hợp lệ."
                };
            }

            var chunks = SplitMessengerChunks(text, 1900);
            if (chunks.Count == 0)
            {
                return new FacebookMessengerSendResult
                {
                    Success = false,
                    ErrorSummary = "Nội dung tin nhắn gửi Messenger không được để trống."
                };
            }

            var endpoint = $"https://graph.facebook.com/{version}/{Uri.EscapeDataString(cleanPageId)}/messages";
            string? firstMessageId = null;
            int chunksSent = 0;

            try
            {
                var client = _httpClientFactory.CreateClient("FacebookGraph");
                foreach (var chunk in chunks)
                {
                    var payload = JsonSerializer.Serialize(new
                    {
                        recipient = new { id = cleanPsid },
                        messaging_type = "RESPONSE",
                        message = new { text = chunk }
                    });

                    using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
                    {
                        Content = new StringContent(payload, Encoding.UTF8, "application/json")
                    };
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", cleanToken);

                    using var response = await client.SendAsync(request, cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);

                    if (!response.IsSuccessStatusCode)
                    {
                        return new FacebookMessengerSendResult
                        {
                            Success = false,
                            FirstMessageId = firstMessageId,
                            ChunksSent = chunksSent,
                            ErrorSummary = ExtractGraphError(body, cleanToken, (int)response.StatusCode)
                        };
                    }

                    chunksSent++;
                    var msgId = ExtractMessengerMessageId(body);
                    if (string.IsNullOrEmpty(firstMessageId) && !string.IsNullOrEmpty(msgId))
                    {
                        firstMessageId = msgId;
                    }
                }

                return new FacebookMessengerSendResult
                {
                    Success = true,
                    FirstMessageId = firstMessageId,
                    ChunksSent = chunksSent
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Meta Graph API Messenger /messages failed for Page {PageId}.", cleanPageId);
                return new FacebookMessengerSendResult
                {
                    Success = false,
                    FirstMessageId = firstMessageId,
                    ChunksSent = chunksSent,
                    ErrorSummary = "Không thể gửi tin nhắn phản hồi qua Messenger Graph API."
                };
            }
        }

        public async Task<FacebookMessengerProfile?> GetMessengerUserProfileAsync(
            string graphApiVersion,
            string pageAccessToken,
            string psid,
            CancellationToken cancellationToken = default)
        {
            var version = NormalizeVersion(graphApiVersion);
            var cleanToken = (pageAccessToken ?? string.Empty).Trim();
            var cleanPsid = (psid ?? string.Empty).Trim();

            if (!PageIdRegex().IsMatch(cleanPsid) || string.IsNullOrWhiteSpace(cleanToken))
            {
                return null;
            }

            var endpoint = $"https://graph.facebook.com/{version}/{Uri.EscapeDataString(cleanPsid)}?fields=first_name,last_name";
            try
            {
                var client = _httpClientFactory.CreateClient("FacebookGraph");
                using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", cleanToken);

                using var response = await client.SendAsync(request, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    return null;
                }

                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                if (string.IsNullOrWhiteSpace(body))
                {
                    return null;
                }

                using var doc = JsonDocument.Parse(body);
                var root = doc.RootElement;
                var firstName = root.TryGetProperty("first_name", out var fn) ? fn.GetString() ?? string.Empty : string.Empty;
                var lastName = root.TryGetProperty("last_name", out var ln) ? ln.GetString() ?? string.Empty : string.Empty;
                if (string.IsNullOrWhiteSpace(firstName) && string.IsNullOrWhiteSpace(lastName))
                {
                    return null;
                }

                return new FacebookMessengerProfile
                {
                    FirstName = firstName.Trim(),
                    LastName = lastName.Trim()
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Meta Graph API profile lookup skipped for PSID {Psid}.", cleanPsid);
                return null;
            }
        }

        private static List<string> SplitMessengerChunks(string? text, int maxLength)
        {
            var normalized = (text ?? string.Empty).Trim();
            var chunks = new List<string>();
            if (string.IsNullOrEmpty(normalized))
            {
                return chunks;
            }

            int offset = 0;
            while (offset < normalized.Length)
            {
                int remaining = normalized.Length - offset;
                if (remaining <= maxLength)
                {
                    chunks.Add(normalized[offset..].Trim());
                    break;
                }

                int splitAt = normalized.LastIndexOf('\n', offset + maxLength, maxLength);
                if (splitAt <= offset)
                {
                    splitAt = normalized.LastIndexOf(' ', offset + maxLength, maxLength);
                }

                if (splitAt <= offset)
                {
                    splitAt = offset + maxLength;
                }

                var piece = normalized[offset..splitAt].Trim();
                if (!string.IsNullOrEmpty(piece))
                {
                    chunks.Add(piece);
                }

                offset = splitAt;
                while (offset < normalized.Length && char.IsWhiteSpace(normalized[offset]))
                {
                    offset++;
                }
            }

            return chunks;
        }

        private static string ExtractMessengerMessageId(string jsonBody)
        {
            if (string.IsNullOrWhiteSpace(jsonBody))
            {
                return string.Empty;
            }

            try
            {
                using var doc = JsonDocument.Parse(jsonBody);
                if (doc.RootElement.TryGetProperty("message_id", out var idEl) && idEl.ValueKind == JsonValueKind.String)
                {
                    return idEl.GetString() ?? string.Empty;
                }
            }
            catch
            {
                // Ignore malformed optional body
            }

            return string.Empty;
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

                        var code = errorObj.TryGetProperty("code", out var codeEl)
                            ? codeEl.ToString()
                            : string.Empty;

                        if (code == "200" ||
                            rawMsg.Contains("publish_actions", StringComparison.OrdinalIgnoreCase))
                        {
                            return "Meta Graph (200): Token hiện tại là Mã Người Dùng (User Access Token) hoặc thiếu quyền 'pages_manage_posts' cho Fanpage (Meta báo deprecated publish_actions). Vui lòng lấy đúng 'access_token' bên trong dữ liệu Trang từ Edge 'me/accounts' hoặc bấm 'Kiểm tra kết nối Page' để hệ thống tự quy đổi.";
                        }

                        var codePrefix = !string.IsNullOrEmpty(code)
                            ? $"Meta Graph ({code}): "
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

        private static async Task<(bool Success, string? PageAccessToken, string? PageName, string ErrorSummary)> TryExchangeUserTokenForPageTokenAsync(
            HttpClient client,
            string version,
            string targetPageId,
            string userAccessToken,
            CancellationToken cancellationToken)
        {
            var directUrl =
                $"https://graph.facebook.com/{version}/{Uri.EscapeDataString(targetPageId)}?fields=id,name,access_token";

            try
            {
                using var directReq = new HttpRequestMessage(HttpMethod.Get, directUrl);
                directReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", userAccessToken);
                using var directResp = await client.SendAsync(directReq, cancellationToken);
                if (directResp.IsSuccessStatusCode)
                {
                    var directBody = await directResp.Content.ReadAsStringAsync(cancellationToken);
                    using var directDoc = JsonDocument.Parse(directBody);
                    var root = directDoc.RootElement;
                    var directName = root.TryGetProperty("name", out var nEl) ? nEl.GetString() : null;
                    if (root.TryGetProperty("access_token", out var tokEl))
                    {
                        var pageToken = tokEl.GetString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(pageToken))
                        {
                            return (true, pageToken, directName, string.Empty);
                        }
                    }
                }

                var accountsUrl =
                    $"https://graph.facebook.com/{version}/me/accounts?fields=id,name,access_token,tasks&limit=100";

                using var accReq = new HttpRequestMessage(HttpMethod.Get, accountsUrl);
                accReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", userAccessToken);
                using var accResp = await client.SendAsync(accReq, cancellationToken);
                if (accResp.IsSuccessStatusCode)
                {
                    var accBody = await accResp.Content.ReadAsStringAsync(cancellationToken);
                    using var accDoc = JsonDocument.Parse(accBody);
                    if (accDoc.RootElement.TryGetProperty("data", out var dataArr) &&
                        dataArr.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in dataArr.EnumerateArray())
                        {
                            var itemId = item.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
                            if (!string.Equals(itemId, targetPageId, StringComparison.OrdinalIgnoreCase))
                            {
                                continue;
                            }

                            var pageName = item.TryGetProperty("name", out var nameEl) ? nameEl.GetString() : null;
                            var pageToken = item.TryGetProperty("access_token", out var tokEl)
                                ? tokEl.GetString()?.Trim()
                                : null;

                            if (item.TryGetProperty("tasks", out var tasksEl) &&
                                tasksEl.ValueKind == JsonValueKind.Array)
                            {
                                var tasks = tasksEl.EnumerateArray()
                                    .Select(t => t.GetString())
                                    .Where(t => !string.IsNullOrEmpty(t))
                                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                                if (tasks.Count > 0 &&
                                    !tasks.Contains("CREATE_CONTENT") &&
                                    !tasks.Contains("MANAGE"))
                                {
                                    return (
                                        false,
                                        null,
                                        pageName,
                                        "Tài khoản của bạn thiếu quyền CREATE_CONTENT hoặc MANAGE trên Fanpage này nên không thể đăng bài.");
                                }
                            }

                            if (!string.IsNullOrWhiteSpace(pageToken))
                            {
                                return (true, pageToken, pageName, string.Empty);
                            }
                        }
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                // Fall through to structured guidance error below
            }

            return (
                false,
                null,
                null,
                "Bạn đang dùng Mã Người Dùng (User Access Token), không phải Page Access Token của Fanpage. Hãy cấp đủ quyền 'pages_show_list' + 'pages_manage_posts' rồi copy trường 'access_token' của Fanpage từ Edge 'me/accounts'.");
        }
    }
}
