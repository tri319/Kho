using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using KhoBackend.Data;
using KhoBackend.DTOs.Chat;
using KhoBackend.DTOs.Common;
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
        public int PromptTokens { get; init; }
        public int CompletionTokens { get; init; }
        public double EstimatedCostUsd { get; init; }
        public bool BudgetExceeded { get; init; }
    }

    public sealed class AiConfigSecretStatus
    {
        public bool HasApiKey { get; init; }
        public string MaskedApiKey { get; init; } = string.Empty;
    }

    public interface ILlmGatewayService
    {
        Task<AiApiConfig> GetOrCreateConfigAsync();
        AiConfigSecretStatus GetSecretStatus(AiApiConfig cfg);
        string ProtectApiKey(string? plainKey);
        Task<ServiceResult<TestAiConnectionResponseDto>> TestConnectionAsync(
            TestAiConnectionRequestDto? request,
            AiApiConfig config,
            CancellationToken cancellationToken = default);
        Task<LlmGatewayResult> GenerateAsync(
            string systemInstruction,
            string userPrompt,
            int maxOutputTokens = 1400,
            CancellationToken cancellationToken = default);
        Task<LlmGatewayResult> GenerateAsync(
            string systemInstruction,
            IReadOnlyList<ChatHistoryItemDto>? history,
            string userPrompt,
            int maxOutputTokens = 1400,
            CancellationToken cancellationToken = default);
    }

    public partial class LlmGatewayService : ILlmGatewayService
    {
        private const int MaxTransientRetries = 2;

        [GeneratedRegex(@"^[a-zA-Z0-9._\-/]{1,80}$", RegexOptions.Compiled)]
        private static partial Regex SafeModelNameRegex();
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IDataProtectionProvider? _dataProtectionProvider;
        private readonly AiTokenBudgetTracker? _budgetTracker;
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
            ILogger<LlmGatewayService>? logger = null,
            AiTokenBudgetTracker? budgetTracker = null)
        {
            _context = context;
            _config = config;
            _httpClientFactory = httpClientFactory;
            _dataProtectionProvider = dataProtectionProvider;
            _logger = logger;
            _budgetTracker = budgetTracker;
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

        public AiConfigSecretStatus GetSecretStatus(AiApiConfig cfg)
        {
            var plainKey = AiApiKeyProtector.Unprotect(_dataProtectionProvider, cfg.ApiKey);
            return new AiConfigSecretStatus
            {
                HasApiKey = !string.IsNullOrWhiteSpace(plainKey),
                MaskedApiKey = MaskApiKey(plainKey)
            };
        }

        public string ProtectApiKey(string? plainKey)
            => AiApiKeyProtector.Protect(_dataProtectionProvider, plainKey);

        public Task<LlmGatewayResult> GenerateAsync(
            string systemInstruction,
            string userPrompt,
            int maxOutputTokens = 1400,
            CancellationToken cancellationToken = default)
            => GenerateAsync(systemInstruction, null, userPrompt, maxOutputTokens, cancellationToken);

        public async Task<LlmGatewayResult> GenerateAsync(
            string systemInstruction,
            IReadOnlyList<ChatHistoryItemDto>? history,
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

            var provider = (cfg.ProviderName ?? "Gemini").Trim().ToLowerInvariant();
            var model = (cfg.ModelName ?? "gemini-2.5-flash").Trim().Replace("models/", "", StringComparison.OrdinalIgnoreCase);
            if (!IsSafeModelName(model))
            {
                return new LlmGatewayResult
                {
                    Success = false,
                    ErrorMessage = "Tên model AI không hợp lệ."
                };
            }

            // Mandatory centralized PII masking before leaving backend boundary
            var anonymizePii = _config.GetValue<bool?>("AiSecurity:AnonymizePiiBeforeExternalCall") ?? true;
            var safeSystem = anonymizePii ? PiiMasker.MaskPiiInText(systemInstruction) : systemInstruction;
            var safeUserPrompt = anonymizePii ? PiiMasker.MaskPiiInText(userPrompt) : userPrompt;
            var safeHistory = SanitizeHistory(history, anonymizePii);

            var dailyBudget = _config.GetValue<long?>("AiSecurity:DailyTokenBudget") ?? 500_000L;
            var estimatedTokens = EstimateRequestTokens(safeSystem, safeHistory, safeUserPrompt, maxOutputTokens);
            long reservedTokens = 0L;
            if (dailyBudget > 0 && _budgetTracker != null)
            {
                if (!_budgetTracker.TryReserve(estimatedTokens, dailyBudget, out var usedToday))
                {
                    _logger?.LogWarning(
                        "Daily AI token budget reached ({UsedToday}/{DailyBudget}). Switching to internal quantitative fallback.",
                        usedToday,
                        dailyBudget);
                    return new LlmGatewayResult
                    {
                        Success = false,
                        BudgetExceeded = true,
                        ErrorMessage = $"Đã chạm ngưỡng ngân sách AI hằng ngày ({usedToday:N0}/{dailyBudget:N0} tokens)."
                    };
                }
                reservedTokens = estimatedTokens;
            }

            var apiKey = AiApiKeyProtector.Unprotect(_dataProtectionProvider, cfg.ApiKey, _logger);
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                if (reservedTokens > 0) _budgetTracker?.Reconcile(reservedTokens, 0L);
                return new LlmGatewayResult
                {
                    Success = false,
                    ErrorMessage = "Chưa cấu hình API Key trên máy chủ."
                };
            }

            var totalDeadlineSec = Math.Clamp(_config.GetValue<int?>("AiSecurity:TotalDeadlineSeconds") ?? 25, 5, 60);
            using var deadlineCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadlineCts.CancelAfter(TimeSpan.FromSeconds(totalDeadlineSec));

            var sw = Stopwatch.StartNew();
            LlmGatewayResult result;
            try
            {
                result = provider switch
                {
                    "openai" => await CallOpenAiCompatibleAsync(
                        "https://api.openai.com/v1/chat/completions",
                        apiKey,
                        string.IsNullOrWhiteSpace(model) ? "gpt-4o-mini" : model,
                        safeSystem,
                        safeHistory,
                        safeUserPrompt,
                        maxOutputTokens,
                        deadlineCts.Token),
                    "deepseek" => await CallOpenAiCompatibleAsync(
                        "https://api.deepseek.com/v1/chat/completions",
                        apiKey,
                        string.IsNullOrWhiteSpace(model) ? "deepseek-chat" : model,
                        safeSystem,
                        safeHistory,
                        safeUserPrompt,
                        maxOutputTokens,
                        deadlineCts.Token),
                    "openrouter" => await CallOpenAiCompatibleAsync(
                        "https://openrouter.ai/api/v1/chat/completions",
                        apiKey,
                        string.IsNullOrWhiteSpace(model) ? "google/gemini-2.0-flash-001" : model,
                        safeSystem,
                        safeHistory,
                        safeUserPrompt,
                        maxOutputTokens,
                        deadlineCts.Token),
                    _ => await CallGeminiWithFallbackAsync(
                        apiKey,
                        model,
                        safeSystem,
                        safeHistory,
                        safeUserPrompt,
                        maxOutputTokens,
                        deadlineCts.Token)
                };
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                result = new LlmGatewayResult
                {
                    Success = false,
                    ModelUsed = model,
                    ErrorMessage = $"Hết thời gian chờ phản hồi AI ({totalDeadlineSec}s)."
                };
            }
            finally
            {
                sw.Stop();
                KhoTelemetry.RecordAiGatewayDurationMs(sw.Elapsed.TotalMilliseconds, provider);
            }

            if (result.Success)
            {
                KhoTelemetry.RecordAiUsage(result.PromptTokens, result.CompletionTokens, result.ModelUsed);
                if (reservedTokens > 0)
                {
                    _budgetTracker?.Reconcile(reservedTokens, result.PromptTokens + result.CompletionTokens);
                }
                else
                {
                    _budgetTracker?.AddUsage(result.PromptTokens + result.CompletionTokens);
                }
            }
            else if (reservedTokens > 0)
            {
                _budgetTracker?.Reconcile(reservedTokens, 0L);
            }

            return result;
        }

        public async Task<ServiceResult<TestAiConnectionResponseDto>> TestConnectionAsync(
            TestAiConnectionRequestDto? request,
            AiApiConfig config,
            CancellationToken cancellationToken = default)
        {
            var keyToTest = !string.IsNullOrWhiteSpace(request?.ApiKey)
                ? request.ApiKey.Trim()
                : AiApiKeyProtector.Unprotect(_dataProtectionProvider, config.ApiKey, _logger);

            var modelToTest = !string.IsNullOrWhiteSpace(request?.ModelName)
                ? request.ModelName.Trim().Replace("models/", "", StringComparison.OrdinalIgnoreCase)
                : config.ModelName;

            if (!string.IsNullOrWhiteSpace(modelToTest) && !IsSafeModelName(modelToTest))
            {
                return ServiceResult<TestAiConnectionResponseDto>.Fail(400, "Tên model AI không hợp lệ.");
            }

            if (string.IsNullOrWhiteSpace(keyToTest))
            {
                return ServiceResult<TestAiConnectionResponseDto>.Fail(400, "Chưa có API Key để kiểm tra.");
            }

            var provider = (config.ProviderName ?? "Gemini").Trim().ToLowerInvariant();
            if (provider is "openai" or "deepseek" or "openrouter")
            {
                var endpoint = provider switch
                {
                    "deepseek" => "https://api.deepseek.com/v1/chat/completions",
                    "openrouter" => "https://openrouter.ai/api/v1/chat/completions",
                    _ => "https://api.openai.com/v1/chat/completions"
                };
                var swOai = Stopwatch.StartNew();
                var pingRes = await CallOpenAiCompatibleAsync(
                    endpoint,
                    keyToTest,
                    string.IsNullOrWhiteSpace(modelToTest) ? (provider == "deepseek" ? "deepseek-chat" : "gpt-4o-mini") : modelToTest,
                    "Trả lời ngắn gọn 2 từ.",
                    Array.Empty<(string, string)>(),
                    "Xin chào",
                    32,
                    cancellationToken);
                swOai.Stop();
                return ServiceResult<TestAiConnectionResponseDto>.Ok(new TestAiConnectionResponseDto
                {
                    Ok = pingRes.Success,
                    Message = pingRes.Success
                        ? $"Kết nối {config.ProviderName} thành công!"
                        : $"Kết nối {config.ProviderName} thất bại: {pingRes.ErrorMessage}",
                    TestedModel = pingRes.ModelUsed,
                    PingReply = pingRes.Success ? pingRes.Content : null,
                    LatencyMs = swOai.ElapsedMilliseconds
                });
            }

            var sw = Stopwatch.StartNew();
            try
            {
                var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(20);

                using var resp = await SendWithRetryAsync(() =>
                {
                    var req = new HttpRequestMessage(HttpMethod.Get, "https://generativelanguage.googleapis.com/v1beta/models");
                    req.Headers.Add("x-goog-api-key", keyToTest);
                    return req;
                }, client, cancellationToken);

                var body = await resp.Content.ReadAsStringAsync(cancellationToken);

                if (!resp.IsSuccessStatusCode)
                {
                    sw.Stop();
                    var errMsg = ExtractGeminiError(body) ?? $"HTTP {(int)resp.StatusCode}";
                    return ServiceResult<TestAiConnectionResponseDto>.Ok(new TestAiConnectionResponseDto
                    {
                        Ok = false,
                        Message = $"Kết nối Gemini thất bại: {errMsg}",
                        LatencyMs = sw.ElapsedMilliseconds
                    });
                }

                var availableModels = ParseAvailableGeminiModels(body);
                string? pingReply = null;
                string? activeModel = modelToTest;

                if (request?.PingGenerate == true)
                {
                    var pingResult = await CallGeminiWithFallbackAsync(
                        keyToTest,
                        modelToTest,
                        "Trả lời ngắn gọn 2 từ.",
                        Array.Empty<(string, string)>(),
                        "Xin chào",
                        64,
                        cancellationToken);

                    if (pingResult.Success)
                    {
                        pingReply = pingResult.Content;
                        activeModel = pingResult.ModelUsed;
                        KhoTelemetry.RecordAiUsage(pingResult.PromptTokens, pingResult.CompletionTokens, pingResult.ModelUsed);
                        _budgetTracker?.AddUsage(pingResult.PromptTokens + pingResult.CompletionTokens);
                    }
                    else
                    {
                        pingReply = $"Cảnh báo ping model: {pingResult.ErrorMessage}";
                    }
                }

                sw.Stop();
                return ServiceResult<TestAiConnectionResponseDto>.Ok(new TestAiConnectionResponseDto
                {
                    Ok = true,
                    Message = $"Kết nối API Gemini thành công! Tìm thấy {availableModels.Count} model hỗ trợ hội thoại.",
                    ModelsCount = availableModels.Count,
                    TestedModel = activeModel,
                    PingReply = pingReply,
                    AvailableModels = availableModels.Take(25).ToList(),
                    LatencyMs = sw.ElapsedMilliseconds
                });
            }
            catch (Exception ex)
            {
                sw.Stop();
                _logger?.LogWarning(ex, "Gemini TestConnection failed.");
                return ServiceResult<TestAiConnectionResponseDto>.Ok(new TestAiConnectionResponseDto
                {
                    Ok = false,
                    Message = "Không thể kết nối tới Google Gemini API. Vui lòng kiểm tra kết nối mạng hoặc thử lại sau.",
                    LatencyMs = sw.ElapsedMilliseconds
                });
            }
        }

        private async Task<LlmGatewayResult> CallOpenAiCompatibleAsync(
            string endpointUrl,
            string apiKey,
            string model,
            string systemInstruction,
            IReadOnlyList<(string Role, string Text)> history,
            string userPrompt,
            int maxOutputTokens,
            CancellationToken cancellationToken)
        {
            try
            {
                var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(18);

                var messages = new List<object>
                {
                    new { role = "system", content = systemInstruction }
                };
                foreach (var (role, text) in history)
                {
                    var openAiRole = string.Equals(role, "model", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(role, "assistant", StringComparison.OrdinalIgnoreCase)
                        ? "assistant"
                        : "user";
                    messages.Add(new { role = openAiRole, content = text });
                }
                messages.Add(new { role = "user", content = userPrompt });

                var payload = JsonSerializer.Serialize(new
                {
                    model,
                    temperature = 0.25,
                    max_tokens = maxOutputTokens,
                    messages
                });

                using var resp = await SendWithRetryAsync(() =>
                {
                    var req = new HttpRequestMessage(HttpMethod.Post, endpointUrl);
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
                    req.Content = new StringContent(payload, Encoding.UTF8, "application/json");
                    return req;
                }, client, cancellationToken);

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
                            var inputLen = systemInstruction.Length + userPrompt.Length + history.Sum(h => h.Text.Length);
                            var (pTok, cTok) = ExtractOpenAiUsage(doc.RootElement, inputLen, text.Length);
                            return new LlmGatewayResult
                            {
                                Success = true,
                                Content = text,
                                ModelUsed = model,
                                PromptTokens = pTok,
                                CompletionTokens = cTok,
                                EstimatedCostUsd = KhoTelemetry.EstimateAiCostUsd(pTok, cTok, model)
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
            IReadOnlyList<(string Role, string Text)> history,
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

            var contents = new List<object>();
            foreach (var (role, text) in history)
            {
                var geminiRole = string.Equals(role, "model", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(role, "assistant", StringComparison.OrdinalIgnoreCase)
                    ? "model"
                    : "user";
                contents.Add(new
                {
                    role = geminiRole,
                    parts = new[] { new { text } }
                });
            }
            contents.Add(new
            {
                role = "user",
                parts = new[] { new { text = userPrompt } }
            });

            var fastPayload = BuildGeminiPayload(systemInstruction, contents, true, maxOutputTokens);
            var stdPayload = BuildGeminiPayload(systemInstruction, contents, false, maxOutputTokens);
            var totalInputChars = systemInstruction.Length + userPrompt.Length + history.Sum(h => h.Text.Length);

            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(14);
            string? lastError = null;

            foreach (var model in candidates)
            {
                var useZeroThinking = SupportsZeroThinking(model);
                for (var thinkingAttempt = 0; thinkingAttempt < 2; thinkingAttempt++)
                {
                    try
                    {
                        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent";
                        var jsonBody = useZeroThinking ? fastPayload : stdPayload;

                        using var resp = await SendWithRetryAsync(() =>
                        {
                            var req = new HttpRequestMessage(HttpMethod.Post, url);
                            req.Headers.Add("x-goog-api-key", apiKey);
                            req.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
                            return req;
                        }, client, cancellationToken);

                        var raw = await resp.Content.ReadAsStringAsync(cancellationToken);

                        if (resp.IsSuccessStatusCode)
                        {
                            var (text, pTok, cTok) = ExtractGeminiTextAndUsage(raw, totalInputChars);
                            if (!string.IsNullOrWhiteSpace(text))
                            {
                                return new LlmGatewayResult
                                {
                                    Success = true,
                                    Content = text,
                                    ModelUsed = model,
                                    PromptTokens = pTok,
                                    CompletionTokens = cTok,
                                    EstimatedCostUsd = KhoTelemetry.EstimateAiCostUsd(pTok, cTok, model)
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

        private async Task<HttpResponseMessage> SendWithRetryAsync(
            Func<HttpRequestMessage> requestFactory,
            HttpClient client,
            CancellationToken cancellationToken)
        {
            var baseDelayMs = Math.Clamp(_config.GetValue<int?>("AiSecurity:RetryBaseDelayMs") ?? 150, 1, 2000);

            for (int attempt = 0; attempt <= MaxTransientRetries; attempt++)
            {
                HttpResponseMessage? response = null;
                try
                {
                    using var req = requestFactory();
                    response = await client.SendAsync(req, cancellationToken);

                    if (!IsTransientStatusCode(response.StatusCode) || attempt == MaxTransientRetries)
                    {
                        return response;
                    }

                    var retryDelay = ComputeRetryDelay(response, attempt, baseDelayMs);
                    _logger?.LogWarning(
                        "Transient LLM HTTP status {StatusCode} on attempt {Attempt}/{MaxAttempts}. Retrying in {DelayMs}ms.",
                        (int)response.StatusCode,
                        attempt + 1,
                        MaxTransientRetries + 1,
                        (int)retryDelay.TotalMilliseconds);

                    response.Dispose();
                    await Task.Delay(retryDelay, cancellationToken);
                }
                catch (HttpRequestException ex) when (attempt < MaxTransientRetries)
                {
                    response?.Dispose();
                    var delay = TimeSpan.FromMilliseconds(baseDelayMs * Math.Pow(2, attempt) + Random.Shared.Next(10, 45));
                    _logger?.LogWarning(ex, "Transient HTTP exception calling LLM (attempt {Attempt}). Retrying in {DelayMs}ms.", attempt + 1, (int)delay.TotalMilliseconds);
                    await Task.Delay(delay, cancellationToken);
                }
                catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested && attempt < MaxTransientRetries)
                {
                    response?.Dispose();
                    var delay = TimeSpan.FromMilliseconds(baseDelayMs * Math.Pow(2, attempt) + Random.Shared.Next(10, 45));
                    _logger?.LogWarning(ex, "LLM HTTP timeout on attempt {Attempt}. Retrying in {DelayMs}ms.", attempt + 1, (int)delay.TotalMilliseconds);
                    await Task.Delay(delay, cancellationToken);
                }
            }

            throw new HttpRequestException("Vượt quá số lần thử lại khi gọi dịch vụ AI.");
        }

        private static bool IsTransientStatusCode(HttpStatusCode code)
            => code == HttpStatusCode.TooManyRequests ||
               code == HttpStatusCode.BadGateway ||
               code == HttpStatusCode.ServiceUnavailable ||
               code == HttpStatusCode.GatewayTimeout;

        private static TimeSpan ComputeRetryDelay(HttpResponseMessage response, int attempt, int baseDelayMs)
        {
            if (response.Headers.RetryAfter != null)
            {
                if (response.Headers.RetryAfter.Delta.HasValue)
                {
                    var ms = Math.Clamp((int)response.Headers.RetryAfter.Delta.Value.TotalMilliseconds, 10, 3000);
                    return TimeSpan.FromMilliseconds(ms);
                }

                if (response.Headers.RetryAfter.Date.HasValue)
                {
                    var delta = response.Headers.RetryAfter.Date.Value - DateTimeOffset.UtcNow;
                    var ms = Math.Clamp((int)delta.TotalMilliseconds, 10, 3000);
                    return TimeSpan.FromMilliseconds(ms);
                }
            }

            var expMs = baseDelayMs * Math.Pow(2, attempt) + Random.Shared.Next(10, 50);
            return TimeSpan.FromMilliseconds(Math.Clamp(expMs, 10, 3000));
        }

        private static IReadOnlyList<(string Role, string Text)> SanitizeHistory(
            IReadOnlyList<ChatHistoryItemDto>? history,
            bool anonymizePii)
        {
            if (history == null || history.Count == 0)
            {
                return Array.Empty<(string, string)>();
            }

            var list = new List<(string Role, string Text)>(6);
            foreach (var h in history.TakeLast(6))
            {
                if (string.IsNullOrWhiteSpace(h.Text)) continue;
                var role = string.Equals(h.Role, "model", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(h.Role, "assistant", StringComparison.OrdinalIgnoreCase)
                    ? "model"
                    : "user";
                var text = anonymizePii ? PiiMasker.MaskPiiInText(h.Text.Trim()) : h.Text.Trim();
                list.Add((role, text));
            }
            return list;
        }

        private static bool IsSafeModelName(string? model)
            => !string.IsNullOrWhiteSpace(model) &&
               !model.Contains("..", StringComparison.Ordinal) &&
               SafeModelNameRegex().IsMatch(model);

        private static long EstimateRequestTokens(
            string systemInstruction,
            IReadOnlyList<(string Role, string Text)> history,
            string userPrompt,
            int maxOutputTokens)
        {
            long inputChars = (systemInstruction?.Length ?? 0L)
                + (userPrompt?.Length ?? 0L)
                + history.Sum(h => (long)(h.Text?.Length ?? 0));
            return Math.Max(64L, (inputChars / 4L) + Math.Clamp(maxOutputTokens, 32, 4096));
        }

        private static string MaskApiKey(string? key)
        {
            if (string.IsNullOrWhiteSpace(key)) return string.Empty;
            var trimmed = key.Trim();
            if (trimmed.Length <= 10) return new string('*', trimmed.Length);
            return $"{trimmed[..6]}***{trimmed[^4..]}";
        }

        private static List<string> ParseAvailableGeminiModels(string body)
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

        private static (int PromptTokens, int CompletionTokens) ExtractOpenAiUsage(
            JsonElement root,
            int fallbackInputChars,
            int fallbackOutputChars)
        {
            int promptTok = 0;
            int completionTok = 0;

            if (root.TryGetProperty("usage", out var usage) && usage.ValueKind == JsonValueKind.Object)
            {
                if (usage.TryGetProperty("prompt_tokens", out var pEl) && pEl.TryGetInt32(out var p))
                    promptTok = p;
                if (usage.TryGetProperty("completion_tokens", out var cEl) && cEl.TryGetInt32(out var c))
                    completionTok = c;
            }

            if (promptTok <= 0) promptTok = Math.Max(1, fallbackInputChars / 4);
            if (completionTok <= 0) completionTok = Math.Max(1, fallbackOutputChars / 4);
            return (promptTok, completionTok);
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

        private static (string? Text, int PromptTokens, int CompletionTokens) ExtractGeminiTextAndUsage(
            string rawJson,
            int fallbackInputChars)
        {
            try
            {
                using var doc = JsonDocument.Parse(rawJson);
                var root = doc.RootElement;
                if (!root.TryGetProperty("candidates", out var cands) || cands.GetArrayLength() == 0)
                    return (null, 0, 0);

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

                var text = sb.ToString();
                int pTok = 0;
                int cTok = 0;
                if (root.TryGetProperty("usageMetadata", out var meta) && meta.ValueKind == JsonValueKind.Object)
                {
                    if (meta.TryGetProperty("promptTokenCount", out var pEl) && pEl.TryGetInt32(out var p))
                        pTok = p;
                    if (meta.TryGetProperty("candidatesTokenCount", out var cEl) && cEl.TryGetInt32(out var c))
                        cTok = c;
                }

                if (pTok <= 0) pTok = Math.Max(1, fallbackInputChars / 4);
                if (cTok <= 0) cTok = Math.Max(1, text.Length / 4);

                return (text, pTok, cTok);
            }
            catch
            {
                return (null, 0, 0);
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
