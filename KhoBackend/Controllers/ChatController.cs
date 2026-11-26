using KhoBackend.Data;
using KhoBackend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

namespace KhoBackend.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class ChatController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _httpClientFactory;

        private static readonly string[] RecommendedModels =
        {
            "gemini-3.5-flash",
            "gemini-3.5-flash-lite",
            "gemini-3.6-flash",
            "gemini-3.1-flash-lite",
            "gemini-flash-lite-latest",
            "gemini-3.7-flash",
            "gemini-3.8-flash",
            "gemini-flash-latest",
            "gemini-3-flash-preview",
            "gemini-3.1-pro-preview",
            "gemini-4-hydrogen"
        };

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

        // Cache snapshot dữ liệu kho trong 15 giây để trả lời liên tiếp cực nhanh
        private static readonly SemaphoreSlim _snapshotLock = new(1, 1);
        private static DateTime _snapshotExpiresUtc = DateTime.MinValue;
        private static string _cachedContextText = string.Empty;
        private static object? _cachedStats;

        private const string DefaultSystemPrompt =
            "Bạn là Trợ lý AI KhoXR của hệ thống Quản lý Kho & Bán hàng. " +
            "Hãy trả lời thật ngắn gọn, súc tích bằng tiếng Việt (tối đa 5-6 ý ngắn nếu liệt kê), đi thẳng vào số liệu thực tế từ máy chủ, định dạng VNĐ dễ đọc và không tự bịa số liệu.";

        public ChatController(
            AppDbContext context,
            IConfiguration config,
            IHttpClientFactory httpClientFactory)
        {
            _context = context;
            _config = config;
            _httpClientFactory = httpClientFactory;
        }

        public class ChatHistoryItem
        {
            public string Role { get; set; } = "user"; // "user" | "model"
            public string Text { get; set; } = string.Empty;
        }

        public class ChatAskRequest
        {
            public string Message { get; set; } = string.Empty;
            public List<ChatHistoryItem>? History { get; set; }
        }

        public class UpdateAiConfigRequest
        {
            public string? ProviderName { get; set; }
            public string? ApiKey { get; set; }
            public string? ModelName { get; set; }
            public bool? IsEnabled { get; set; }
            public string? SystemPrompt { get; set; }
        }

        public class TestAiConnectionRequest
        {
            public string? ApiKey { get; set; }
            public string? ModelName { get; set; }
            public bool PingGenerate { get; set; } = false;
        }

        private async Task<AiApiConfig> GetOrCreateConfigAsync()
        {
            var cfg = await _context.AiApiConfigs.OrderBy(c => c.Id).FirstOrDefaultAsync();
            if (cfg != null) return cfg;

            var seedKey = _config["Gemini:ApiKey"] ?? string.Empty;
            var seedModel = _config["Gemini:DefaultModel"] ?? "gemini-3.5-flash";

            cfg = new AiApiConfig
            {
                ProviderName = "Gemini",
                ApiKey = seedKey,
                ModelName = seedModel,
                IsEnabled = true,
                SystemPrompt = DefaultSystemPrompt,
                UpdatedAt = DateTime.UtcNow,
                UpdatedBy = "System"
            };
            _context.AiApiConfigs.Add(cfg);
            await _context.SaveChangesAsync();
            return cfg;
        }

        private static string MaskApiKey(string? key)
        {
            if (string.IsNullOrWhiteSpace(key)) return string.Empty;
            var trimmed = key.Trim();
            if (trimmed.Length <= 10) return new string('*', trimmed.Length);
            return $"{trimmed[..6]}••••••••{trimmed[^4..]}";
        }

        private string GetCurrentActorLabel()
        {
            return User.FindFirstValue(ClaimTypes.Email)
                ?? User.FindFirstValue(JwtRegisteredClaimNames.Email)
                ?? User.FindFirstValue(ClaimTypes.Name)
                ?? "Admin";
        }

        /// <summary>
        /// Lấy cấu hình kết nối API Gemini hiện tại (ẩn API Key nếu không phải Admin)
        /// </summary>
        [HttpGet("Config")]
        public async Task<IActionResult> GetConfig()
        {
            var cfg = await GetOrCreateConfigAsync();
            var isAdmin = User.IsInRole("Admin");

            return Ok(new
            {
                providerName = cfg.ProviderName,
                hasApiKey = !string.IsNullOrWhiteSpace(cfg.ApiKey),
                maskedApiKey = MaskApiKey(cfg.ApiKey),
                apiKey = isAdmin ? cfg.ApiKey : null,
                modelName = string.IsNullOrWhiteSpace(cfg.ModelName) ? "gemini-3.5-flash" : cfg.ModelName,
                isEnabled = cfg.IsEnabled,
                systemPrompt = string.IsNullOrWhiteSpace(cfg.SystemPrompt) ? DefaultSystemPrompt : cfg.SystemPrompt,
                updatedAt = cfg.UpdatedAt,
                updatedBy = cfg.UpdatedBy,
                isAdmin,
                recommendedModels = RecommendedModels
            });
        }

        /// <summary>
        /// Cập nhật cấu hình API Key, Model và trạng thái kết nối Chatbot (Chỉ Admin)
        /// </summary>
        [Authorize(Roles = "Admin")]
        [HttpPut("Config")]
        public async Task<IActionResult> UpdateConfig([FromBody] UpdateAiConfigRequest request)
        {
            var cfg = await GetOrCreateConfigAsync();

            if (!string.IsNullOrWhiteSpace(request.ProviderName))
                cfg.ProviderName = request.ProviderName.Trim();

            if (!string.IsNullOrWhiteSpace(request.ApiKey))
                cfg.ApiKey = request.ApiKey.Trim();

            if (!string.IsNullOrWhiteSpace(request.ModelName))
                cfg.ModelName = request.ModelName.Trim().Replace("models/", "", StringComparison.OrdinalIgnoreCase);

            if (request.IsEnabled.HasValue)
                cfg.IsEnabled = request.IsEnabled.Value;

            if (request.SystemPrompt != null)
                cfg.SystemPrompt = string.IsNullOrWhiteSpace(request.SystemPrompt)
                    ? DefaultSystemPrompt
                    : request.SystemPrompt.Trim();

            cfg.UpdatedAt = DateTime.UtcNow;
            cfg.UpdatedBy = GetCurrentActorLabel();

            _context.AuditLogs.Add(new AuditLog
            {
                ActorEmail = GetCurrentActorLabel(),
                ActorName = User.FindFirstValue(ClaimTypes.Name) ?? "Admin",
                Action = "UPDATE_AI_CONFIG",
                EntityType = "AiApiConfig",
                EntityId = cfg.Id,
                Details = $"Cập nhật AI Config: Model={cfg.ModelName}, Enabled={cfg.IsEnabled}",
                CreatedAt = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Đã lưu cấu hình kết nối API Gemini lên máy chủ.",
                providerName = cfg.ProviderName,
                hasApiKey = !string.IsNullOrWhiteSpace(cfg.ApiKey),
                maskedApiKey = MaskApiKey(cfg.ApiKey),
                modelName = cfg.ModelName,
                isEnabled = cfg.IsEnabled,
                systemPrompt = cfg.SystemPrompt,
                updatedAt = cfg.UpdatedAt,
                updatedBy = cfg.UpdatedBy
            });
        }

        /// <summary>
        /// Kiểm tra kết nối API Gemini & lấy danh sách model khả dụng (Chỉ Admin)
        /// </summary>
        [Authorize(Roles = "Admin")]
        [HttpPost("TestConnection")]
        public async Task<IActionResult> TestConnection([FromBody] TestAiConnectionRequest? request)
        {
            var cfg = await GetOrCreateConfigAsync();
            var keyToTest = !string.IsNullOrWhiteSpace(request?.ApiKey) ? request.ApiKey.Trim() : cfg.ApiKey?.Trim();
            var modelToTest = !string.IsNullOrWhiteSpace(request?.ModelName)
                ? request.ModelName.Trim().Replace("models/", "", StringComparison.OrdinalIgnoreCase)
                : cfg.ModelName;

            if (string.IsNullOrWhiteSpace(keyToTest))
            {
                return BadRequest(new { ok = false, message = "Chưa có API Key Gemini để kiểm tra." });
            }

            var sw = Stopwatch.StartNew();
            try
            {
                var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(20);

                using var req = new HttpRequestMessage(HttpMethod.Get, "https://generativelanguage.googleapis.com/v1beta/models");
                req.Headers.Add("x-goog-api-key", keyToTest);

                using var resp = await client.SendAsync(req);
                var body = await resp.Content.ReadAsStringAsync();

                if (!resp.IsSuccessStatusCode)
                {
                    sw.Stop();
                    var errMsg = ExtractGeminiErrorMessage(body) ?? $"HTTP {(int)resp.StatusCode}";
                    return Ok(new
                    {
                        ok = false,
                        message = $"Kết nối Gemini thất bại: {errMsg}",
                        latencyMs = sw.ElapsedMilliseconds
                    });
                }

                var availableModels = new List<string>();
                using (var doc = JsonDocument.Parse(body))
                {
                    if (doc.RootElement.TryGetProperty("models", out var modelsArr) && modelsArr.ValueKind == JsonValueKind.Array)
                    {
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
                    }
                }

                string? pingReply = null;
                string? activeModel = modelToTest;
                if (request?.PingGenerate == true)
                {
                    var (okPing, text, usedModel, pingErr) = await CallGeminiWithFallbackAsync(
                        keyToTest,
                        modelToTest,
                        "Trả lời ngắn gọn 2 từ.",
                        null,
                        "Xin chào");
                    if (okPing)
                    {
                        pingReply = text;
                        activeModel = usedModel;
                    }
                    else
                    {
                        pingReply = $"Cảnh báo ping model: {pingErr}";
                    }
                }

                sw.Stop();
                return Ok(new
                {
                    ok = true,
                    message = $"Kết nối API Gemini thành công! Tìm thấy {availableModels.Count} model hỗ trợ hội thoại.",
                    modelsCount = availableModels.Count,
                    testedModel = activeModel,
                    pingReply,
                    availableModels = availableModels.Take(25).ToList(),
                    latencyMs = sw.ElapsedMilliseconds
                });
            }
            catch (Exception ex)
            {
                sw.Stop();
                return Ok(new
                {
                    ok = false,
                    message = $"Lỗi kết nối tới Google Gemini API: {ex.Message}",
                    latencyMs = sw.ElapsedMilliseconds
                });
            }
        }

        /// <summary>
        /// Gửi câu hỏi tới Chatbot AI (lấy dữ liệu thời gian thực từ máy chủ SQL Server)
        /// </summary>
        [HttpPost("Ask")]
        public async Task<IActionResult> Ask([FromBody] ChatAskRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Message))
            {
                return BadRequest(new { message = "Nội dung câu hỏi không được để trống." });
            }

            var cfg = await GetOrCreateConfigAsync();
            if (!cfg.IsEnabled)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                {
                    message = "Trợ lý AI Chatbot hiện đang được tắt bởi Quản trị viên."
                });
            }

            if (string.IsNullOrWhiteSpace(cfg.ApiKey))
            {
                return BadRequest(new
                {
                    message = "Chưa cấu hình API Key Gemini trên máy chủ. Vui lòng vào Quản lý API để thiết lập."
                });
            }

            // 1. Lấy dữ liệu thời gian thực (có cache ngắn 20s) từ database trên máy chủ
            var trimmedMsg = request.Message.Trim();
            var (contextText, snapshotStats) = await GetCachedWarehouseContextAsync();

            var customInstruction = string.IsNullOrWhiteSpace(cfg.SystemPrompt)
                ? DefaultSystemPrompt
                : cfg.SystemPrompt.Trim();

            var isShortGreeting = trimmedMsg.Length <= 15 &&
                (trimmedMsg.Equals("hi", StringComparison.OrdinalIgnoreCase) ||
                 trimmedMsg.Equals("hello", StringComparison.OrdinalIgnoreCase) ||
                 trimmedMsg.Equals("chào", StringComparison.OrdinalIgnoreCase) ||
                 trimmedMsg.Equals("xin chào", StringComparison.OrdinalIgnoreCase));

            var effectiveContext = isShortGreeting
                ? string.Join("\n", contextText.Split('\n').Take(8))
                : contextText;

            var fullSystemInstruction =
                $"{customInstruction}\n" +
                $"Người hỏi: {GetCurrentActorLabel()} ({(User.IsInRole("Admin") ? "Admin" : "NV")}) | Giờ VN: {DateTime.UtcNow.AddHours(7):dd/MM/yyyy HH:mm}.\n" +
                $"=== DỮ LIỆU MÁY CHỦ KHOXR ===\n{effectiveContext}";

            // 2. Gọi Gemini API (tắt thinking overhead cho Flash để trả lời nhanh ~1s + tự động fallback)
            var (success, replyText, usedModel, errorMessage) = await CallGeminiWithFallbackAsync(
                cfg.ApiKey.Trim(),
                cfg.ModelName,
                fullSystemInstruction,
                request.History,
                trimmedMsg);

            if (!success)
            {
                return StatusCode(StatusCodes.Status502BadGateway, new
                {
                    message = errorMessage ?? "Không thể nhận phản hồi từ Gemini API."
                });
            }

            return Ok(new
            {
                reply = replyText,
                modelUsed = usedModel,
                timestamp = DateTime.UtcNow,
                stats = snapshotStats
            });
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
            bool disableThinking)
        {
            object generationConfig = disableThinking
                ? new
                {
                    temperature = 0.25,
                    maxOutputTokens = 450,
                    thinkingConfig = new { thinkingBudget = 0 }
                }
                : new
                {
                    temperature = 0.25,
                    maxOutputTokens = 450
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

        private async Task<(bool Ok, string Reply, string ModelUsed, string? Error)> CallGeminiWithFallbackAsync(
            string apiKey,
            string preferredModel,
            string systemInstruction,
            List<ChatHistoryItem>? history,
            string userMessage)
        {
            var candidatesToTry = new List<string>();
            if (!string.IsNullOrWhiteSpace(preferredModel))
                candidatesToTry.Add(preferredModel.Trim().Replace("models/", "", StringComparison.OrdinalIgnoreCase));

            foreach (var fb in FallbackFlashModels)
            {
                if (!candidatesToTry.Contains(fb, StringComparer.OrdinalIgnoreCase))
                    candidatesToTry.Add(fb);
            }

            var contents = new List<object>();
            if (history != null && history.Count > 0)
            {
                foreach (var h in history.TakeLast(6))
                {
                    if (string.IsNullOrWhiteSpace(h.Text)) continue;
                    var role = string.Equals(h.Role, "model", StringComparison.OrdinalIgnoreCase) ? "model" : "user";
                    contents.Add(new
                    {
                        role,
                        parts = new[] { new { text = h.Text.Trim() } }
                    });
                }
            }

            contents.Add(new
            {
                role = "user",
                parts = new[] { new { text = userMessage } }
            });

            var fastPayloadJson = BuildGeminiPayloadJson(systemInstruction, contents, disableThinking: true);
            var standardPayloadJson = BuildGeminiPayloadJson(systemInstruction, contents, disableThinking: false);

            var client = _httpClientFactory.CreateClient();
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

                        // Nếu model không hỗ trợ thinkingConfig -> thử lại ngay không có thinkingConfig
                        if (resp.StatusCode == HttpStatusCode.BadRequest && useZeroThinking)
                        {
                            useZeroThinking = false;
                            continue;
                        }

                        // Chỉ fallback nếu model bị quá tải (503/429) hoặc không tìm thấy/deprecated (404)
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
                        lastError = $"[{model}] {ex.Message}";
                        break;
                    }
                }
            }

            return (false, string.Empty, preferredModel, lastError ?? "Tất cả model Gemini đang bận, vui lòng thử lại sau giây lát.");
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
                    // Bỏ qua phần suy nghĩ nội bộ (thought: true) của Gemini 3.x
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

        private static string? ExtractGeminiErrorMessage(string rawJson)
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

        private async Task<(string ContextText, object Stats)> GetCachedWarehouseContextAsync()
        {
            if (DateTime.UtcNow < _snapshotExpiresUtc && !string.IsNullOrEmpty(_cachedContextText) && _cachedStats != null)
            {
                return (_cachedContextText, _cachedStats);
            }

            await _snapshotLock.WaitAsync();
            try
            {
                if (DateTime.UtcNow < _snapshotExpiresUtc && !string.IsNullOrEmpty(_cachedContextText) && _cachedStats != null)
                {
                    return (_cachedContextText, _cachedStats);
                }

                var (text, stats) = await BuildWarehouseContextAsync();
                _cachedContextText = text;
                _cachedStats = stats;
                _snapshotExpiresUtc = DateTime.UtcNow.AddSeconds(20);
                return (text, stats);
            }
            finally
            {
                _snapshotLock.Release();
            }
        }

        private async Task<(string ContextText, object Stats)> BuildWarehouseContextAsync()
        {
            var vi = CultureInfo.GetCultureInfo("vi-VN");
            var nowVn = DateTime.UtcNow.AddHours(7);

            var categories = await _context.Categories.AsNoTracking()
                .Select(c => new { c.Id, c.Name })
                .ToListAsync();
            var catMap = categories.ToDictionary(c => c.Id, c => c.Name);

            var products = await _context.Products.AsNoTracking()
                .Select(p => new
                {
                    p.Id,
                    p.Sku,
                    p.Name,
                    p.CategoryId,
                    p.Price,
                    p.CostPrice,
                    p.StockQuantity,
                    p.MinStockLevel,
                    p.ExpiryDate
                })
                .OrderBy(p => p.StockQuantity)
                .ToListAsync();

            var customers = await _context.Customers.AsNoTracking()
                .Select(c => new { c.Id, c.Name, c.Phone, c.TotalPurchased })
                .OrderByDescending(c => c.TotalPurchased)
                .ToListAsync();
            var custMap = customers.ToDictionary(c => c.Id, c => c.Name);

            var suppliers = await _context.Suppliers.AsNoTracking()
                .Select(s => new { s.Id, s.Name, s.Phone })
                .Take(10)
                .ToListAsync();

            var orders = await _context.Orders.AsNoTracking()
                .Select(o => new
                {
                    o.Id,
                    o.CustomerId,
                    o.OrderDate,
                    o.Status,
                    o.TotalAmount,
                    o.PaidAmount
                })
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            var activeOrderIds = orders.Where(o => o.Status != "CANCELLED").Select(o => o.Id).ToHashSet();
            var activeOrderItems = await _context.OrderItems.AsNoTracking()
                .Where(oi => activeOrderIds.Contains(oi.OrderId))
                .Select(oi => new { oi.OrderId, oi.ProductId, oi.Quantity, oi.Price, oi.CostPrice })
                .ToListAsync();

            var vouchers = await _context.InventoryVouchers.AsNoTracking()
                .Select(v => new
                {
                    v.VoucherNumber,
                    v.Type,
                    v.VoucherDate,
                    v.PartnerName,
                    v.TotalQuantity,
                    v.TotalAmount
                })
                .OrderByDescending(v => v.VoucherDate)
                .Take(8)
                .ToListAsync();

            var usersCount = await _context.Users.AsNoTracking().CountAsync();
            var usersList = await _context.Users.AsNoTracking()
                .Select(u => new { u.Name, u.Email, u.Role })
                .Take(15)
                .ToListAsync();

            // Tổng hợp tài chính & tồn kho
            var totalProducts = products.Count;
            var totalStockQty = products.Sum(p => p.StockQuantity);
            var totalInvRetail = products.Sum(p => (double)p.StockQuantity * p.Price);
            var totalInvCost = products.Sum(p => (double)p.StockQuantity * p.CostPrice);

            var lowStockList = products.Where(p => p.StockQuantity <= p.MinStockLevel).ToList();
            var expiringList = products
                .Where(p => p.ExpiryDate.HasValue && (p.ExpiryDate.Value.Date - DateTime.UtcNow.Date).TotalDays <= 30)
                .OrderBy(p => p.ExpiryDate)
                .ToList();

            var activeOrders = orders.Where(o => o.Status != "CANCELLED").ToList();
            var completedOrders = orders.Count(o => o.Status == "COMPLETED");
            var pendingOrders = orders.Count(o => o.Status == "PENDING");
            var shippedOrders = orders.Count(o => o.Status == "SHIPPED");
            var cancelledOrders = orders.Count(o => o.Status == "CANCELLED");

            var totalRevenue = activeOrders.Sum(o => o.TotalAmount);
            var totalDebt = activeOrders.Sum(o => Math.Max(0, o.TotalAmount - o.PaidAmount));
            var prodCostMap = products.ToDictionary(p => p.Id, p => p.CostPrice > 0 ? p.CostPrice : p.Price * 0.78);
            var prodNameMap = products.ToDictionary(p => p.Id, p => p.Name);

            double totalCogs = activeOrderItems.Sum(oi =>
            {
                var unitCost = oi.CostPrice > 0
                    ? oi.CostPrice
                    : (prodCostMap.TryGetValue(oi.ProductId, out var cp) ? cp : oi.Price * 0.78);
                return unitCost * oi.Quantity;
            });
            double grossProfit = totalRevenue - totalCogs;
            var recentItemsByOrder = activeOrderItems
                .GroupBy(oi => oi.OrderId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var sb = new StringBuilder();
            sb.AppendLine("[1. TỔNG QUAN HỆ THỐNG]");
            sb.AppendLine($"- Tổng mặt hàng: {totalProducts} | Tổng tồn kho: {totalStockQty}");
            sb.AppendLine($"- Giá trị kho (giá bán): {totalInvRetail.ToString("N0", vi)} đ | Vốn kho: {totalInvCost.ToString("N0", vi)} đ");
            sb.AppendLine($"- Đơn hàng: {orders.Count} (Hoàn thành: {completedOrders}, Chờ: {pendingOrders}, Giao: {shippedOrders}, Hủy: {cancelledOrders})");
            sb.AppendLine($"- Doanh thu: {totalRevenue.ToString("N0", vi)} đ | Giá vốn: {totalCogs.ToString("N0", vi)} đ | Lợi nhuận gộp: {grossProfit.ToString("N0", vi)} đ");
            sb.AppendLine($"- Công nợ phải thu: {totalDebt.ToString("N0", vi)} đ");
            sb.AppendLine($"- Khách hàng: {customers.Count} | NCC: {suppliers.Count} | Danh mục: {categories.Count} | Nhân sự: {usersCount}");
            sb.AppendLine();

            sb.AppendLine("[2. DANH MỤC HÀNG HÓA]");
            foreach (var c in categories)
            {
                var cnt = products.Count(p => p.CategoryId == c.Id);
                sb.AppendLine($"- {c.Name}: {cnt} SP");
            }
            sb.AppendLine();

            sb.AppendLine("[3. CẢNH BÁO TỒN KHO THẤP]");
            if (lowStockList.Count == 0)
            {
                sb.AppendLine("- Không có mặt hàng dưới định mức.");
            }
            else
            {
                foreach (var p in lowStockList.Take(15))
                {
                    sb.AppendLine($"- [{p.Sku}] {p.Name}: Tồn {p.StockQuantity}/{p.MinStockLevel} | Giá {p.Price.ToString("N0", vi)}đ");
                }
            }
            sb.AppendLine();

            sb.AppendLine("[4. CẢNH BÁO HẠN SỬ DỤNG (<= 30 NGÀY / HẾT HẠN)]");
            if (expiringList.Count == 0)
            {
                sb.AppendLine("- Không có sản phẩm cận hạn hoặc hết hạn.");
            }
            else
            {
                foreach (var p in expiringList.Take(15))
                {
                    var daysLeft = (int)Math.Floor((p.ExpiryDate!.Value.Date - nowVn.Date).TotalDays);
                    var status = daysLeft < 0 ? $"HẾT HẠN {-daysLeft} ngày" : $"Còn {daysLeft} ngày";
                    sb.AppendLine($"- [{p.Sku}] {p.Name}: HSD {p.ExpiryDate:dd/MM/yyyy} ({status}) | Tồn {p.StockQuantity}");
                }
            }
            sb.AppendLine();

            sb.AppendLine("[5. SẢN PHẨM TIÊU BIỂU (TỐI ĐA 35)]");
            foreach (var p in products.Take(35))
            {
                catMap.TryGetValue(p.CategoryId, out var catName);
                var expStr = p.ExpiryDate.HasValue ? $"|HSD:{p.ExpiryDate:dd/MM/yy}" : "";
                sb.AppendLine($"- [{p.Sku}] {p.Name} ({catName ?? "Khác"}) | Tồn:{p.StockQuantity}/{p.MinStockLevel} | Bán:{p.Price.ToString("N0", vi)}{expStr}");
            }
            sb.AppendLine();

            sb.AppendLine("[6. 10 ĐƠN HÀNG GẦN NHẤT]");
            foreach (var o in orders.Take(10))
            {
                custMap.TryGetValue(o.CustomerId, out var custName);
                var debt = Math.Max(0, o.TotalAmount - o.PaidAmount);
                var itemsDesc = recentItemsByOrder.TryGetValue(o.Id, out var oItems)
                    ? string.Join(", ", oItems.Select(i => $"{(prodNameMap.TryGetValue(i.ProductId, out var pn) ? pn : $"SP#{i.ProductId}")} x{i.Quantity}"))
                    : "";
                sb.AppendLine($"- #{o.Id} {o.OrderDate.AddHours(7):dd/MM HH:mm} | KH:{custName ?? $"#{o.CustomerId}"} | {o.Status} | Tổng:{o.TotalAmount.ToString("N0", vi)} | Nợ:{debt.ToString("N0", vi)} | [{itemsDesc}]");
            }
            sb.AppendLine();

            sb.AppendLine("[7. 8 PHIẾU KHO GẦN NHẤT]");
            foreach (var v in vouchers)
            {
                sb.AppendLine($"- {v.VoucherNumber}({v.Type}) {v.VoucherDate.AddHours(7):dd/MM} | {v.PartnerName ?? "--"} | SL:{v.TotalQuantity} | {v.TotalAmount.ToString("N0", vi)}đ");
            }
            sb.AppendLine();

            sb.AppendLine("[8. TOP KHÁCH HÀNG & NCC]");
            foreach (var c in customers.Take(8))
            {
                var custDebt = activeOrders.Where(o => o.CustomerId == c.Id).Sum(o => Math.Max(0, o.TotalAmount - o.PaidAmount));
                sb.AppendLine($"- KH {c.Name} ({c.Phone}) | Mua:{c.TotalPurchased.ToString("N0", vi)} | Nợ:{custDebt.ToString("N0", vi)}");
            }
            foreach (var s in suppliers)
            {
                sb.AppendLine($"- NCC {s.Name} ({s.Phone})");
            }
            sb.AppendLine();

            sb.AppendLine("[9. NHÂN SỰ]");
            foreach (var u in usersList)
            {
                sb.AppendLine($"- {u.Name} ({u.Email}) - {u.Role}");
            }

            var stats = new
            {
                totalProducts,
                totalStockQty,
                lowStockCount = lowStockList.Count,
                expiringCount = expiringList.Count,
                pendingOrders,
                totalDebt
            };

            return (sb.ToString(), stats);
        }
    }
}
