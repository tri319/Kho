using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using KhoBackend.Data;
using KhoBackend.Helpers;
using KhoBackend.Models;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations.Copilot
{
    public sealed class LlmGatewayResult
    {
        public bool Success { get; init; }
        public string Content { get; init; } = string.Empty;
        public string ModelUsed { get; init; } = string.Empty;
        public string? ErrorMessage { get; init; }
    }

    public interface ILlmGatewayService
    {
        Task<AiApiConfig> GetOrCreateConfigAsync();
        Task<LlmGatewayResult> GenerateAsync(
            string systemInstruction,
            string userPrompt,
            int maxOutputTokens = 1400,
            CancellationToken cancellationToken = default);
    }

    public class LlmGatewayService : ILlmGatewayService
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IDataProtectionProvider? _dataProtectionProvider;
        private readonly ILogger<LlmGatewayService>? _logger;

        private static readonly string[] FallbackGeminiFlashModels =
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

        public LlmGatewayService(
            AppDbContext context,
            IConfiguration config,
            IHttpClientFactory httpClientFactory,
            IDataProtectionProvider? dataProtectionProvider = null,
            ILogger<LlmGatewayService>? logger = null)
        {
            _context = context;
            _config = config;
            _httpClientFactory = httpClientFactory;
            _dataProtectionProvider = dataProtectionProvider;
            _logger = logger;
        }

        public async Task<AiApiConfig> GetOrCreateConfigAsync()
        {
            var cfg = await _context.AiApiConfigs.AsNoTracking().OrderBy(c => c.Id).FirstOrDefaultAsync();
            if (cfg != null) return cfg;

            var seedKey = _config["Gemini:ApiKey"] ?? string.Empty;
            var seedModel = _config["Gemini:DefaultModel"] ?? "gemini-3.5-flash";

            return new AiApiConfig
            {
                ProviderName = "Gemini",
                ApiKey = seedKey,
                ModelName = seedModel,
                IsEnabled = true,
                UpdatedAt = DateTime.UtcNow,
                UpdatedBy = "System"
            };
        }

        public async Task<LlmGatewayResult> GenerateAsync(
            string systemInstruction,
            string userPrompt,
            int maxOutputTokens = 1400,
            CancellationToken cancellationToken = default)
        {
            var cfg = await GetOrCreateConfigAsync();
            if (!cfg.IsEnabled)
            {
                return new LlmGatewayResult
                {
                    Success = false,
                    ErrorMessage = "Trợ lý AI hiện đang được tắt bởi Quản trị viên."
                };
            }

            var apiKey = AiApiKeyProtector.Unprotect(_dataProtectionProvider, cfg.ApiKey);
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                return new LlmGatewayResult
                {
                    Success = false,
                    ErrorMessage = "Chưa cấu hình API Key trên máy chủ."
                };
            }

            var provider = (cfg.ProviderName ?? "Gemini").Trim().ToLowerInvariant();
            var model = (cfg.ModelName ?? "gemini-3.5-flash").Trim().Replace("models/", "", StringComparison.OrdinalIgnoreCase);

            var anonymizePii = _config.GetValue<bool?>("AiSecurity:AnonymizePiiBeforeExternalCall") ?? true;
            if (anonymizePii)
            {
                systemInstruction = PiiMasker.MaskPiiInText(systemInstruction);
                userPrompt = PiiMasker.MaskPiiInText(userPrompt);
            }

            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                return provider switch
                {
                    "openai" => await CallOpenAiCompatibleAsync(
                        "https://api.openai.com/v1/chat/completions",
                        apiKey,
                        string.IsNullOrWhiteSpace(model) ? "gpt-4o-mini" : model,
                        systemInstruction,
                        userPrompt,
                        maxOutputTokens,
                        cancellationToken),
                    "deepseek" => await CallOpenAiCompatibleAsync(
                        "https://api.deepseek.com/v1/chat/completions",
                        apiKey,
                        string.IsNullOrWhiteSpace(model) ? "deepseek-chat" : model,
                        systemInstruction,
                        userPrompt,
                        maxOutputTokens,
                        cancellationToken),
                    "openrouter" => await CallOpenAiCompatibleAsync(
                        "https://openrouter.ai/api/v1/chat/completions",
                        apiKey,
                        string.IsNullOrWhiteSpace(model) ? "google/gemini-2.0-flash-001" : model,
                        systemInstruction,
                        userPrompt,
                        maxOutputTokens,
                        cancellationToken),
                    _ => await CallGeminiWithFallbackAsync(
                        apiKey,
                        model,
                        systemInstruction,
                        userPrompt,
                        maxOutputTokens,
                        cancellationToken)
                };
            }
            finally
            {
                sw.Stop();
                KhoTelemetry.RecordAiGatewayDurationMs(sw.Elapsed.TotalMilliseconds, provider);
            }
        }

        private async Task<LlmGatewayResult> CallOpenAiCompatibleAsync(
            string endpointUrl,
            string apiKey,
            string model,
            string systemInstruction,
            string userPrompt,
            int maxOutputTokens,
            CancellationToken cancellationToken)
        {
            try
            {
                var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(18);

                var payload = JsonSerializer.Serialize(new
                {
                    model,
                    temperature = 0.25,
                    max_tokens = maxOutputTokens,
                    messages = new[]
                    {
                        new { role = "system", content = systemInstruction },
                        new { role = "user", content = userPrompt }
                    }
                });

                using var req = new HttpRequestMessage(HttpMethod.Post, endpointUrl);
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
                req.Content = new StringContent(payload, Encoding.UTF8, "application/json");

                using var resp = await client.SendAsync(req, cancellationToken);
                var raw = await resp.Content.ReadAsStringAsync(cancellationToken);

                if (!resp.IsSuccessStatusCode)
                {
                    return new LlmGatewayResult
                    {
                        Success = false,
                        ModelUsed = model,
                        ErrorMessage = $"[{model}] HTTP {(int)resp.StatusCode}"
                    };
                }

                using var doc = JsonDocument.Parse(raw);
                if (doc.RootElement.TryGetProperty("choices", out var choices) &&
                    choices.ValueKind == JsonValueKind.Array &&
                    choices.GetArrayLength() > 0)
                {
                    var first = choices[0];
                    if (first.TryGetProperty("message", out var msg) &&
                        msg.TryGetProperty("content", out var contentEl))
                    {
                        var text = contentEl.GetString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(text))
                        {
                            return new LlmGatewayResult
                            {
                                Success = true,
                                Content = text,
                                ModelUsed = model
                            };
                        }
                    }
                }

                return new LlmGatewayResult
                {
                    Success = false,
                    ModelUsed = model,
                    ErrorMessage = "LLM trả về phản hồi rỗng."
                };
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "LLM Gateway call failed for model {Model}", model);
                return new LlmGatewayResult
                {
                    Success = false,
                    ModelUsed = model,
                    ErrorMessage = "Không thể kết nối tới dịch vụ AI."
                };
            }
        }

        private async Task<LlmGatewayResult> CallGeminiWithFallbackAsync(
            string apiKey,
            string preferredModel,
            string systemInstruction,
            string userPrompt,
            int maxOutputTokens,
            CancellationToken cancellationToken)
        {
            var candidates = new List<string>();
            if (!string.IsNullOrWhiteSpace(preferredModel))
                candidates.Add(preferredModel);

            foreach (var fb in FallbackGeminiFlashModels)
            {
                if (!candidates.Contains(fb, StringComparer.OrdinalIgnoreCase))
                    candidates.Add(fb);
            }

            var contents = new[]
            {
                new { role = "user", parts = new[] { new { text = userPrompt } } }
            };

            var fastPayload = BuildGeminiPayload(systemInstruction, contents, true, maxOutputTokens);
            var stdPayload = BuildGeminiPayload(systemInstruction, contents, false, maxOutputTokens);

            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(14);
            string? lastError = null;

            foreach (var model in candidates)
            {
                var useZeroThinking = SupportsZeroThinking(model);
                for (var attempt = 0; attempt < 2; attempt++)
                {
                    try
                    {
                        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent";
                        using var req = new HttpRequestMessage(HttpMethod.Post, url);
                        req.Headers.Add("x-goog-api-key", apiKey);
                        req.Content = new StringContent(useZeroThinking ? fastPayload : stdPayload, Encoding.UTF8, "application/json");

                        using var resp = await client.SendAsync(req, cancellationToken);
                        var raw = await resp.Content.ReadAsStringAsync(cancellationToken);

                        if (resp.IsSuccessStatusCode)
                        {
                            var text = ExtractGeminiText(raw);
                            if (!string.IsNullOrWhiteSpace(text))
                            {
                                return new LlmGatewayResult
                                {
                                    Success = true,
                                    Content = text,
                                    ModelUsed = model
                                };
                            }
                            lastError = "Gemini trả về nội dung rỗng.";
                            break;
                        }

                        lastError = ExtractGeminiError(raw) ?? $"HTTP {(int)resp.StatusCode}";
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

                        return new LlmGatewayResult
                        {
                            Success = false,
                            ModelUsed = model,
                            ErrorMessage = $"[{model}] {lastError}"
                        };
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogWarning(ex, "Gemini Gateway fallback call failed for model {Model}", model);
                        lastError = $"[{model}] Không thể kết nối tới dịch vụ AI.";
                        break;
                    }
                }
            }

            return new LlmGatewayResult
            {
                Success = false,
                ModelUsed = preferredModel,
                ErrorMessage = lastError ?? "Không thể kết nối tới Gemini API."
            };
        }

        private static bool SupportsZeroThinking(string model)
        {
            var m = model.ToLowerInvariant();
            if (m.Contains("lite") || m.Contains("pro") || m.Contains("gemma")) return false;
            return m.Contains("gemini-3") || m.Contains("gemini-2.5") || m.Contains("gemini-flash");
        }

        private static string BuildGeminiPayload(string systemInstruction, object contents, bool disableThinking, int maxOutputTokens)
        {
            object generationConfig = disableThinking
                ? new { temperature = 0.25, maxOutputTokens, thinkingConfig = new { thinkingBudget = 0 } }
                : new { temperature = 0.25, maxOutputTokens };

            return JsonSerializer.Serialize(new
            {
                systemInstruction = new { parts = new[] { new { text = systemInstruction } } },
                contents,
                generationConfig
            });
        }

        private static string? ExtractGeminiText(string rawJson)
        {
            try
            {
                using var doc = JsonDocument.Parse(rawJson);
                if (!doc.RootElement.TryGetProperty("candidates", out var cands) || cands.GetArrayLength() == 0)
                    return null;
                var parts = cands[0].GetProperty("content").GetProperty("parts");
                var sb = new StringBuilder();
                foreach (var part in parts.EnumerateArray())
                {
                    if (part.TryGetProperty("thought", out var th) && th.ValueKind == JsonValueKind.True) continue;
                    if (part.TryGetProperty("text", out var txtEl))
                    {
                        var t = txtEl.GetString();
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

        private static string? ExtractGeminiError(string rawJson)
        {
            try
            {
                using var doc = JsonDocument.Parse(rawJson);
                if (doc.RootElement.TryGetProperty("error", out var err) && err.TryGetProperty("message", out var msg))
                    return msg.GetString();
            }
            catch { }
            return null;
        }
    }
}
