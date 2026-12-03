using System.Net;
using System.Text;
using System.Text.Json;
using KhoBackend.DTOs.Chat;
using KhoBackend.Helpers;

namespace KhoBackend.Services.Implementations.Chat
{
    internal static class GeminiChatTransport
    {
        private static readonly string[] FallbackFlashModels =
        {
            "gemini-3.5-flash-lite",
            "gemini-3.5-flash",
            "gemini-3.6-flash",
            "gemini-3.1-flash-lite",
            "gemini-flash-lite-latest",
            "gemini-3.7-flash",
            "gemini-3.8-flash",
            "gemini-flash-latest"
        };

        public static string MaskApiKey(string? key)
        {
            if (string.IsNullOrWhiteSpace(key)) return string.Empty;
            var trimmed = key.Trim();
            if (trimmed.Length <= 10) return new string('*', trimmed.Length);
            return $"{trimmed[..6]}***{trimmed[^4..]}";
        }

        public static List<string> ParseAvailableModels(string body)
        {
            var availableModels = new List<string>();
            using var doc = JsonDocument.Parse(body);
            if (!doc.RootElement.TryGetProperty("models", out var modelsArr) || modelsArr.ValueKind != JsonValueKind.Array)
            {
                return availableModels;
            }

            foreach (var m in modelsArr.EnumerateArray())
            {
                var name = m.TryGetProperty("name", out var nEl) ? nEl.GetString() : null;
                if (string.IsNullOrWhiteSpace(name)) continue;

                bool supportsGen = false;
                if (m.TryGetProperty("supportedGenerationMethods", out var methodsEl) && methodsEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var meth in methodsEl.EnumerateArray())
                    {
                        if (meth.GetString() == "generateContent")
                        {
                            supportsGen = true;
                            break;
                        }
                    }
                }

                if (supportsGen)
                {
                    availableModels.Add(name.Replace("models/", "", StringComparison.OrdinalIgnoreCase));
                }
            }

            return availableModels;
        }

        public static async Task<(bool Ok, string Reply, string ModelUsed, string? Error)> CallGeminiWithFallbackAsync(
            IHttpClientFactory httpClientFactory,
            IConfiguration config,
            ILogger? logger,
            string apiKey,
            string preferredModel,
            string systemInstruction,
            List<ChatHistoryItemDto>? history,
            string userMessage,
            int maxOutputTokens = 450)
        {
            var candidatesToTry = new List<string>();
            if (!string.IsNullOrWhiteSpace(preferredModel))
                candidatesToTry.Add(preferredModel.Trim().Replace("models/", "", StringComparison.OrdinalIgnoreCase));

            foreach (var fb in FallbackFlashModels)
            {
                if (!candidatesToTry.Contains(fb, StringComparer.OrdinalIgnoreCase))
                    candidatesToTry.Add(fb);
            }

            var anonymizePii = config.GetValue<bool?>("AiSecurity:AnonymizePiiBeforeExternalCall") ?? true;
            if (anonymizePii)
            {
                systemInstruction = PiiMasker.MaskPiiInText(systemInstruction);
                userMessage = PiiMasker.MaskPiiInText(userMessage);
            }

            var contents = new List<object>();
            if (history != null && history.Count > 0)
            {
                foreach (var h in history.TakeLast(6))
                {
                    if (string.IsNullOrWhiteSpace(h.Text)) continue;
                    var role = string.Equals(h.Role, "model", StringComparison.OrdinalIgnoreCase) ? "model" : "user";
                    var hText = anonymizePii ? PiiMasker.MaskPiiInText(h.Text.Trim()) : h.Text.Trim();
                    contents.Add(new
                    {
                        role,
                        parts = new[] { new { text = hText } }
                    });
                }
            }

            contents.Add(new
            {
                role = "user",
                parts = new[] { new { text = userMessage } }
            });

            var fastPayloadJson = BuildGeminiPayloadJson(systemInstruction, contents, disableThinking: true, maxOutputTokens);
            var standardPayloadJson = BuildGeminiPayloadJson(systemInstruction, contents, disableThinking: false, maxOutputTokens);

            var client = httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(10);

            string? lastError = null;

            foreach (var model in candidatesToTry)
            {
                var useZeroThinking = SupportsZeroThinkingBudget(model);
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    var payloadToSend = useZeroThinking ? fastPayloadJson : standardPayloadJson;
                    try
                    {
                        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent";
                        using var httpReq = new HttpRequestMessage(HttpMethod.Post, url);
                        httpReq.Headers.Add("x-goog-api-key", apiKey);
                        httpReq.Content = new StringContent(payloadToSend, Encoding.UTF8, "application/json");

                        using var resp = await client.SendAsync(httpReq);
                        var raw = await resp.Content.ReadAsStringAsync();

                        if (resp.IsSuccessStatusCode)
                        {
                            var text = ExtractGeminiReplyText(raw);
                            if (!string.IsNullOrWhiteSpace(text))
                            {
                                return (true, text, model, null);
                            }
                            lastError = "Gemini trả về nội dung rỗng.";
                            break;
                        }

                        var parsedErr = ExtractGeminiErrorMessage(raw) ?? $"HTTP {(int)resp.StatusCode}";
                        lastError = $"[{model}] {parsedErr}";

                        if (resp.StatusCode == HttpStatusCode.BadRequest && useZeroThinking)
                        {
                            useZeroThinking = false;
                            continue;
                        }

                        if (resp.StatusCode == HttpStatusCode.ServiceUnavailable ||
                            resp.StatusCode == (HttpStatusCode)429 ||
                            resp.StatusCode == HttpStatusCode.NotFound)
                        {
                            break;
                        }

                        return (false, string.Empty, model, lastError);
                    }
                    catch (Exception ex)
                    {
                        logger?.LogWarning(ex, "Gemini call failed for model {Model}", model);
                        lastError = $"[{model}] Không thể kết nối tới dịch vụ AI.";
                        break;
                    }
                }
            }

            return (false, string.Empty, preferredModel, lastError ?? "Tất cả model Gemini đang bận, vui lòng thử lại sau giây lát.");
        }

        public static string? ExtractGeminiErrorMessage(string rawJson)
        {
            try
            {
                using var doc = JsonDocument.Parse(rawJson);
                if (doc.RootElement.TryGetProperty("error", out var err) &&
                    err.TryGetProperty("message", out var msg))
                {
                    return msg.GetString();
                }
            }
            catch { }
            return null;
        }

        private static bool SupportsZeroThinkingBudget(string modelName)
        {
            var m = modelName.ToLowerInvariant();
            if (m.Contains("lite") || m.Contains("pro") || m.Contains("gemma"))
                return false;
            return m.Contains("gemini-3") || m.Contains("gemini-2.5") || m.Contains("gemini-flash");
        }

        private static string BuildGeminiPayloadJson(
            string systemInstruction,
            List<object> contents,
            bool disableThinking,
            int maxOutputTokens = 450)
        {
            object generationConfig = disableThinking
                ? new
                {
                    temperature = 0.25,
                    maxOutputTokens,
                    thinkingConfig = new { thinkingBudget = 0 }
                }
                : new
                {
                    temperature = 0.25,
                    maxOutputTokens
                };

            return JsonSerializer.Serialize(new
            {
                systemInstruction = new
                {
                    parts = new[] { new { text = systemInstruction } }
                },
                contents,
                generationConfig
            });
        }

        private static string? ExtractGeminiReplyText(string rawJson)
        {
            try
            {
                using var doc = JsonDocument.Parse(rawJson);
                if (!doc.RootElement.TryGetProperty("candidates", out var cands) || cands.GetArrayLength() == 0)
                    return null;

                var first = cands[0];
                if (!first.TryGetProperty("content", out var content) ||
                    !content.TryGetProperty("parts", out var parts) ||
                    parts.ValueKind != JsonValueKind.Array)
                {
                    return null;
                }

                var sb = new StringBuilder();
                foreach (var part in parts.EnumerateArray())
                {
                    if (part.TryGetProperty("thought", out var thoughtEl) &&
                        thoughtEl.ValueKind == JsonValueKind.True)
                    {
                        continue;
                    }

                    if (part.TryGetProperty("text", out var textEl))
                    {
                        var t = textEl.GetString();
                        if (!string.IsNullOrWhiteSpace(t))
                        {
                            if (sb.Length > 0) sb.AppendLine();
                            sb.Append(t.Trim());
                        }
                    }
                }

                return sb.ToString();
            }
            catch
            {
                return null;
            }
        }
    }
}
