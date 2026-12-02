using KhoBackend.Data;
using KhoBackend.DTOs.Chat;
using KhoBackend.DTOs.Common;
using KhoBackend.Helpers;
using KhoBackend.Models;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace KhoBackend.Services.Implementations
{
    public class AiChatService : IAiChatService
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IAuditLogService _auditLogService;
        private readonly IDataProtectionProvider? _dataProtectionProvider;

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

        private static readonly SemaphoreSlim _snapshotLock = new(1, 1);
        private static DateTime _snapshotExpiresUtc = DateTime.MinValue;
        private static string _cachedContextText = string.Empty;
        private static ChatStatsDto? _cachedStats;

        private const string DefaultSystemPrompt =
            "Bạn là Trợ lý AI KhoXR của hệ thống Quản lý Kho & Bán hàng. " +
            "Hãy trả lời thật ngắn gọn, súc tích bằng tiếng Việt (tối đa 5-6 ý ngắn nếu liệt kê), đi thẳng vào số liệu thực tế từ máy chủ, định dạng VNĐ dễ đọc và không tự bịa số liệu.";

        public AiChatService(
            AppDbContext context,
            IConfiguration config,
            IHttpClientFactory httpClientFactory,
            IAuditLogService auditLogService,
            IDataProtectionProvider? dataProtectionProvider = null)
        {
            _context = context;
            _config = config;
            _httpClientFactory = httpClientFactory;
            _auditLogService = auditLogService;
            _dataProtectionProvider = dataProtectionProvider;
        }

        private string UnprotectApiKey(string? storedKey)
            => AiApiKeyProtector.Unprotect(_dataProtectionProvider, storedKey);

        public async Task<AiConfigResponseDto> GetConfigAsync(bool isAdmin)
        {
            var cfg = await GetOrCreateConfigAsync();
            var plainKey = UnprotectApiKey(cfg.ApiKey);

            return new AiConfigResponseDto
            {
                ProviderName = cfg.ProviderName,
                HasApiKey = !string.IsNullOrWhiteSpace(plainKey),
                MaskedApiKey = MaskApiKey(plainKey),
                ApiKey = null, // Tuyệt đối không trả raw API key ra response
                ModelName = string.IsNullOrWhiteSpace(cfg.ModelName) ? "gemini-3.5-flash" : cfg.ModelName,
                IsEnabled = cfg.IsEnabled,
                SystemPrompt = string.IsNullOrWhiteSpace(cfg.SystemPrompt) ? DefaultSystemPrompt : cfg.SystemPrompt,
                UpdatedAt = cfg.UpdatedAt,
                UpdatedBy = cfg.UpdatedBy,
                IsAdmin = isAdmin,
                RecommendedModels = RecommendedModels
            };
        }

        public async Task<UpdateAiConfigResponseDto> UpdateConfigAsync(
            UpdateAiConfigRequestDto request,
            string actorEmail,
            string actorName)
        {
            var cfg = await GetOrCreateConfigAsync();

            if (!string.IsNullOrWhiteSpace(request.ProviderName))
                cfg.ProviderName = request.ProviderName.Trim();

            if (!string.IsNullOrWhiteSpace(request.ApiKey))
            {
                cfg.ApiKey = AiApiKeyProtector.Protect(_dataProtectionProvider, request.ApiKey);
            }
            else if (!string.IsNullOrWhiteSpace(cfg.ApiKey) && !AiApiKeyProtector.IsProtected(cfg.ApiKey))
            {
                cfg.ApiKey = AiApiKeyProtector.Protect(_dataProtectionProvider, cfg.ApiKey);
            }

            if (!string.IsNullOrWhiteSpace(request.ModelName))
                cfg.ModelName = request.ModelName.Trim().Replace("models/", "", StringComparison.OrdinalIgnoreCase);

            if (request.IsEnabled.HasValue)
                cfg.IsEnabled = request.IsEnabled.Value;

            if (request.SystemPrompt != null)
                cfg.SystemPrompt = string.IsNullOrWhiteSpace(request.SystemPrompt)
                    ? DefaultSystemPrompt
                    : request.SystemPrompt.Trim();

            cfg.UpdatedAt = DateTime.UtcNow;
            cfg.UpdatedBy = actorEmail;

            _auditLogService.AddLog(
                actorEmail,
                actorName,
                "UPDATE_AI_CONFIG",
                "AiApiConfig",
                cfg.Id,
                $"Cập nhật AI Config: Model={cfg.ModelName}, Enabled={cfg.IsEnabled}");

            await _context.SaveChangesAsync();

            var plainKey = UnprotectApiKey(cfg.ApiKey);
            return new UpdateAiConfigResponseDto
            {
                Message = "Đã lưu cấu hình kết nối API Gemini lên máy chủ.",
                ProviderName = cfg.ProviderName,
                HasApiKey = !string.IsNullOrWhiteSpace(plainKey),
                MaskedApiKey = MaskApiKey(plainKey),
                ModelName = cfg.ModelName,
                IsEnabled = cfg.IsEnabled,
                SystemPrompt = cfg.SystemPrompt,
                UpdatedAt = cfg.UpdatedAt,
                UpdatedBy = cfg.UpdatedBy
            };
        }

        public async Task<ServiceResult<TestAiConnectionResponseDto>> TestConnectionAsync(TestAiConnectionRequestDto? request)
        {
            var cfg = await GetOrCreateConfigAsync();
            var keyToTest = !string.IsNullOrWhiteSpace(request?.ApiKey)
                ? request.ApiKey.Trim()
                : UnprotectApiKey(cfg.ApiKey);
            var modelToTest = !string.IsNullOrWhiteSpace(request?.ModelName)
                ? request.ModelName.Trim().Replace("models/", "", StringComparison.OrdinalIgnoreCase)
                : cfg.ModelName;

            if (string.IsNullOrWhiteSpace(keyToTest))
            {
                return ServiceResult<TestAiConnectionResponseDto>.Fail(400, "Chưa có API Key Gemini để kiểm tra.");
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
                    return ServiceResult<TestAiConnectionResponseDto>.Ok(new TestAiConnectionResponseDto
                    {
                        Ok = false,
                        Message = $"Kết nối Gemini thất bại: {errMsg}",
                        LatencyMs = sw.ElapsedMilliseconds
                    });
                }

                var availableModels = ParseAvailableModels(body);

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
                return ServiceResult<TestAiConnectionResponseDto>.Ok(new TestAiConnectionResponseDto
                {
                    Ok = false,
                    Message = $"Lỗi kết nối tới Google Gemini API: {ex.Message}",
                    LatencyMs = sw.ElapsedMilliseconds
                });
            }
        }

        public async Task<ServiceResult<ChatAskResponseDto>> AskAsync(
            ChatAskRequestDto request,
            string actorLabel,
            bool isAdmin)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Message))
            {
                return ServiceResult<ChatAskResponseDto>.Fail(400, "Nội dung câu hỏi không được để trống.");
            }

            var cfg = await GetOrCreateConfigAsync();
            if (!cfg.IsEnabled)
            {
                return ServiceResult<ChatAskResponseDto>.Fail(503, "Trợ lý AI Chatbot hiện đang được tắt bởi Quản trị viên.");
            }

            var plainKey = UnprotectApiKey(cfg.ApiKey);
            if (string.IsNullOrWhiteSpace(plainKey))
            {
                return ServiceResult<ChatAskResponseDto>.Fail(400, "Chưa cấu hình API Key Gemini trên máy chủ. Vui lòng vào Quản lý API để thiết lập.");
            }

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
                $"Người hỏi: {actorLabel} ({(isAdmin ? "Admin" : "NV")}) | Giờ VN: {DateTime.UtcNow.AddHours(7):dd/MM/yyyy HH:mm}.\n" +
                $"=== DỮ LIỆU MÁY CHỦ KHOXR ===\n{effectiveContext}";

            var (success, replyText, usedModel, errorMessage) = await CallGeminiWithFallbackAsync(
                plainKey,
                cfg.ModelName,
                fullSystemInstruction,
                request.History,
                trimmedMsg);

            if (!success)
            {
                return ServiceResult<ChatAskResponseDto>.Fail(502, errorMessage ?? "Không thể nhận phản hồi từ Gemini API.");
            }

            return ServiceResult<ChatAskResponseDto>.Ok(new ChatAskResponseDto
            {
                Reply = replyText,
                ModelUsed = usedModel,
                Timestamp = DateTime.UtcNow,
                Stats = snapshotStats
            });
        }

        public async Task<ServiceResult<ProductAiAdvisorResponseDto>> AdviseProductsAsync(
            ProductAiAdvisorRequestDto request,
            string actorLabel,
            bool isAdmin)
        {
            var distinctIds = request?.ProductIds?
                .Where(id => id > 0)
                .Distinct()
                .ToList() ?? new List<int>();

            if (distinctIds.Count == 0)
            {
                return ServiceResult<ProductAiAdvisorResponseDto>.Fail(400, "Vui lòng chọn hoặc lọc ít nhất 1 sản phẩm để AI phân tích.");
            }

            var taskType = NormalizeTaskType(request!.TaskType);
            var vi = CultureInfo.GetCultureInfo("vi-VN");
            var nowUtc = DateTime.UtcNow;
            var todayUtc = nowUtc.Date;
            var nowVn = nowUtc.AddHours(7);

            var categories = await _context.Categories.AsNoTracking()
                .Select(c => new { c.Id, c.Name })
                .ToListAsync();
            var catMap = categories.ToDictionary(c => c.Id, c => c.Name);

            var matchedProducts = await _context.Products.AsNoTracking()
                .Where(p => distinctIds.Contains(p.Id))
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
                    p.ExpiryDate,
                    p.CreatedAt
                })
                .ToListAsync();

            if (matchedProducts.Count == 0)
            {
                return ServiceResult<ProductAiAdvisorResponseDto>.Fail(404, "Không tìm thấy sản phẩm nào khớp với danh sách ID đã gửi.");
            }

            decimal totalCostValue = 0m;
            decimal totalRetailValue = 0m;
            int totalStockUnits = 0;
            int expiredCount = 0;
            int expiringSoonCount = 0;
            int lowStockCount = 0;

            foreach (var p in matchedProducts)
            {
                totalStockUnits += p.StockQuantity;
                totalCostValue += p.CostPrice * p.StockQuantity;
                totalRetailValue += p.Price * p.StockQuantity;
                if (p.StockQuantity <= p.MinStockLevel) lowStockCount++;

                if (p.ExpiryDate.HasValue)
                {
                    var daysLeft = (p.ExpiryDate.Value.Date - todayUtc).TotalDays;
                    if (daysLeft < 0) expiredCount++;
                    else if (daysLeft <= 30) expiringSoonCount++;
                }
            }

            // Prioritise up to 35 most critical products for LLM context
            var topProducts = matchedProducts
                .OrderBy(p => p.ExpiryDate.HasValue ? 0 : 1)
                .ThenBy(p => p.ExpiryDate ?? DateTime.MaxValue)
                .ThenByDescending(p => p.CostPrice * p.StockQuantity)
                .ThenBy(p => p.CreatedAt)
                .Take(35)
                .ToList();

            var summaryDto = new ProductAiAdvisorSummaryDto
            {
                TotalMatchedProducts = matchedProducts.Count,
                AnalyzedDetailCount = topProducts.Count,
                TotalStockUnits = totalStockUnits,
                TotalCostValue = totalCostValue,
                TotalRetailValue = totalRetailValue,
                ExpiredCount = expiredCount,
                ExpiringSoonCount = expiringSoonCount,
                LowStockCount = lowStockCount
            };

            List<(string Sku, string Name, decimal Price, int SoldQty)> topSellers = new();
            if (taskType == "combo_bundling")
            {
                var sinceUtc = nowUtc.AddDays(-60);
                var topSellerRows = await _context.OrderItems.AsNoTracking()
                    .Where(oi => oi.Order != null && oi.Order.OrderDate >= sinceUtc && oi.Order.Status != "Cancelled")
                    .GroupBy(oi => oi.ProductId)
                    .Select(g => new
                    {
                        ProductId = g.Key,
                        SoldQty = g.Sum(x => x.Quantity)
                    })
                    .OrderByDescending(x => x.SoldQty)
                    .Take(10)
                    .ToListAsync();

                var sellerIds = topSellerRows.Select(x => x.ProductId).ToList();
                var sellerProducts = await _context.Products.AsNoTracking()
                    .Where(p => sellerIds.Contains(p.Id))
                    .Select(p => new { p.Id, p.Sku, p.Name, p.Price })
                    .ToListAsync();
                var sellerMap = sellerProducts.ToDictionary(p => p.Id);

                foreach (var row in topSellerRows)
                {
                    if (sellerMap.TryGetValue(row.ProductId, out var sp))
                    {
                        topSellers.Add((sp.Sku, sp.Name, sp.Price, row.SoldQty));
                    }
                }
            }

            var sbContext = new StringBuilder();
            sbContext.AppendLine($"Thời gian VN: {nowVn:dd/MM/yyyy HH:mm} | Người yêu cầu: {actorLabel} ({(isAdmin ? "Admin" : "NV")})");
            sbContext.AppendLine($"Điều kiện lọc: {(string.IsNullOrWhiteSpace(request.FilterContextSummary) ? "Tập sản phẩm đang chọn" : request.FilterContextSummary.Trim())}");
            sbContext.AppendLine($"Tổng quan toàn bộ {matchedProducts.Count} mã: {totalStockUnits:N0} đơn vị tồn | Tổng vốn tồn: {totalCostValue.ToString("N0", vi)} đ | Tổng giá trị bán: {totalRetailValue.ToString("N0", vi)} đ | Hết hạn: {expiredCount} | Cận date <=30d: {expiringSoonCount} | Tồn thấp: {lowStockCount}");
            sbContext.AppendLine($"Chi tiết {topProducts.Count} mã trọng tâm:");

            foreach (var p in topProducts)
            {
                var catName = catMap.TryGetValue(p.CategoryId, out var cn) ? cn : "Khác";
                var costVal = p.CostPrice * p.StockQuantity;
                var shelfInfo = p.ExpiryDate.HasValue
                    ? $"HSD:{p.ExpiryDate.Value:dd/MM/yyyy} (còn {(int)(p.ExpiryDate.Value.Date - todayUtc).TotalDays} ngày)"
                    : $"Lưu kho {(int)Math.Max(0, (nowUtc - p.CreatedAt).TotalDays)} ngày";
                sbContext.AppendLine($"- [{p.Sku}] {p.Name} ({catName}) | Tồn: {p.StockQuantity} (Min {p.MinStockLevel}) | Giá vốn: {p.CostPrice.ToString("N0", vi)}đ | Giá bán: {p.Price.ToString("N0", vi)}đ | Vốn chôn: {costVal.ToString("N0", vi)}đ | {shelfInfo}");
            }

            if (topSellers.Count > 0)
            {
                sbContext.AppendLine("Top sản phẩm bán chạy 60 ngày qua (từ SQL Server Orders):");
                foreach (var ts in topSellers)
                {
                    sbContext.AppendLine($"- [{ts.Sku}] {ts.Name} | Giá bán: {ts.Price.ToString("N0", vi)}đ | Đã bán 60d: {ts.SoldQty}");
                }
            }

            var taskInstruction = BuildAdvisorTaskInstruction(taskType, request.CustomPrompt);
            var systemInstruction =
                "Bạn là Cố vấn Chiến lược Kinh doanh & Vận hành Kho cấp cao của hệ thống KhoXR. " +
                "Trả lời bằng tiếng Việt rõ ràng, có cấu trúc Markdown (tiêu đề ngắn, gạch đầu dòng, con số cụ thể từ dữ liệu SQL Server được cung cấp, đơn vị VNĐ). Không bịa đặt mã SKU hoặc số liệu ngoài ngữ cảnh.";

            var userPrompt = $"{taskInstruction}\n\n=== DỮ LIỆU TẬP SẢN PHẨM ĐANG LỌC ===\n{sbContext}";

            var cfg = await GetOrCreateConfigAsync();
            var plainKey = UnprotectApiKey(cfg.ApiKey);
            if (cfg.IsEnabled && !string.IsNullOrWhiteSpace(plainKey))
            {
                var (success, replyText, usedModel, errorMessage) = await CallGeminiWithFallbackAsync(
                    plainKey,
                    cfg.ModelName,
                    systemInstruction,
                    null,
                    userPrompt,
                    maxOutputTokens: 1400);

                if (success && !string.IsNullOrWhiteSpace(replyText))
                {
                    return ServiceResult<ProductAiAdvisorResponseDto>.Ok(new ProductAiAdvisorResponseDto
                    {
                        Advice = replyText,
                        TaskType = taskType,
                        ModelUsed = usedModel,
                        UsedFallback = false,
                        Timestamp = DateTime.UtcNow,
                        Summary = summaryDto
                    });
                }

                var fallbackFromErr = BuildQuantitativeFallbackAdvice(
                    taskType,
                    request.FilterContextSummary,
                    request.CustomPrompt,
                    summaryDto,
                    topProducts.Select(p => (p.Sku, p.Name, p.Price, p.CostPrice, p.StockQuantity, p.MinStockLevel, p.ExpiryDate, p.CreatedAt)).ToList(),
                    topSellers,
                    todayUtc,
                    nowUtc,
                    vi);

                return ServiceResult<ProductAiAdvisorResponseDto>.Ok(new ProductAiAdvisorResponseDto
                {
                    Advice = fallbackFromErr,
                    TaskType = taskType,
                    ModelUsed = "SQL-Quant-Fallback",
                    UsedFallback = true,
                    Notice = $"Không thể kết nối Gemini ({errorMessage ?? "lỗi mạng/API"}). Đã tự động tạo bản phân tích định lượng từ SQL Server. Admin có thể kiểm tra lại API Key tại Cài đặt AI.",
                    Timestamp = DateTime.UtcNow,
                    Summary = summaryDto
                });
            }

            var fallbackText = BuildQuantitativeFallbackAdvice(
                taskType,
                request.FilterContextSummary,
                request.CustomPrompt,
                summaryDto,
                topProducts.Select(p => (p.Sku, p.Name, p.Price, p.CostPrice, p.StockQuantity, p.MinStockLevel, p.ExpiryDate, p.CreatedAt)).ToList(),
                topSellers,
                todayUtc,
                nowUtc,
                vi);

            var reasonNotice = !cfg.IsEnabled
                ? "Trợ lý AI đang tắt. Đã tạo bản phân tích định lượng từ SQL Server; Admin có thể bật lại trong Cài đặt API AI."
                : "Chưa cấu hình API Key Gemini. Đã tạo bản phân tích định lượng từ SQL Server; Admin có thể nhập API Key tại Cài đặt API AI để dùng Gemini.";

            return ServiceResult<ProductAiAdvisorResponseDto>.Ok(new ProductAiAdvisorResponseDto
            {
                Advice = fallbackText,
                TaskType = taskType,
                ModelUsed = "SQL-Quant-Fallback",
                UsedFallback = true,
                Notice = reasonNotice,
                Timestamp = DateTime.UtcNow,
                Summary = summaryDto
            });
        }

        private async Task<AiApiConfig> GetOrCreateConfigAsync()
        {
            var cfg = await _context.AiApiConfigs.OrderBy(c => c.Id).FirstOrDefaultAsync();
            if (cfg != null) return cfg;

            var seedKey = AiApiKeyProtector.Protect(_dataProtectionProvider, _config["Gemini:ApiKey"]);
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
            return $"{trimmed[..6]}***{trimmed[^4..]}";
        }

        private static List<string> ParseAvailableModels(string body)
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

        private async Task<(bool Ok, string Reply, string ModelUsed, string? Error)> CallGeminiWithFallbackAsync(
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

            var fastPayloadJson = BuildGeminiPayloadJson(systemInstruction, contents, disableThinking: true, maxOutputTokens);
            var standardPayloadJson = BuildGeminiPayloadJson(systemInstruction, contents, disableThinking: false, maxOutputTokens);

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

        private async Task<(string ContextText, ChatStatsDto Stats)> GetCachedWarehouseContextAsync()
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

        private async Task<(string ContextText, ChatStatsDto Stats)> BuildWarehouseContextAsync()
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

            var totalProducts = products.Count;
            var totalStockQty = products.Sum(p => p.StockQuantity);
            var totalInvRetail = products.Sum(p => p.StockQuantity * p.Price);
            var totalInvCost = products.Sum(p => p.StockQuantity * p.CostPrice);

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
            var prodCostMap = products.ToDictionary(p => p.Id, p => p.CostPrice > 0m ? p.CostPrice : p.Price * 0.78m);
            var prodNameMap = products.ToDictionary(p => p.Id, p => p.Name);

            decimal totalCogs = activeOrderItems.Sum(oi =>
            {
                var unitCost = oi.CostPrice > 0m
                    ? oi.CostPrice
                    : (prodCostMap.TryGetValue(oi.ProductId, out var cp) ? cp : oi.Price * 0.78m);
                return unitCost * oi.Quantity;
            });
            decimal grossProfit = totalRevenue - totalCogs;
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

            var stats = new ChatStatsDto
            {
                TotalProducts = totalProducts,
                TotalStockQty = totalStockQty,
                LowStockCount = lowStockList.Count,
                ExpiringCount = expiringList.Count,
                PendingOrders = pendingOrders,
                TotalDebt = totalDebt
            };

            return (sb.ToString(), stats);
        }

        private static string NormalizeTaskType(string? taskType)
        {
            var t = (taskType ?? string.Empty).Trim().ToLowerInvariant();
            return t switch
            {
                "business_clearance" or "combo_bundling" or "marketing_campaign"
                    or "inventory_capital" or "warehouse_tasks" or "custom_task" => t,
                _ => "business_clearance"
            };
        }

        private static string BuildAdvisorTaskInstruction(string taskType, string? customPrompt)
        {
            var note = string.IsNullOrWhiteSpace(customPrompt) ? string.Empty : $"\nYêu cầu bổ sung của quản lý: {customPrompt.Trim()}";
            return taskType switch
            {
                "business_clearance" =>
                    "NHIỆM VỤ: Đề xuất Chiến lược Kinh doanh & Xả hàng Bậc thang.\n" +
                    "Hãy phân nhóm sản phẩm theo mức độ khẩn cấp (hết hạn / cận date theo số ngày còn lại hoặc số ngày tồn đọng), đề xuất % giảm giá bậc thang cụ thể (ví dụ 10%, 20%, 35%, 50%), ước tính dòng tiền thu hồi dự kiến so với rủi ro phải hủy bỏ mất 100% vốn." + note,
                "combo_bundling" =>
                    "NHIỆM VỤ: Đề xuất Chiến lược Ghép Combo & Bán chéo.\n" +
                    "Dựa trên danh sách Top sản phẩm bán chạy 60 ngày qua và nhóm hàng đang lọc, hãy thiết kế 3-5 gói Combo cụ thể (tên Combo, thành phần SKU bán chạy + SKU cần đẩy, giá bán đề xuất, mức tiết kiệm cho khách) để tối ưu tốc độ ra hàng." + note,
                "marketing_campaign" =>
                    "NHIỆM VỤ: Soạn Nội dung Marketing & Khuyến mãi Thực chiến.\n" +
                    "Hãy viết: (1) 1 bài đăng Facebook Fanpage thu hút, (2) 1 mẫu tin nhắn Zalo/SMS gửi khách quen, (3) 3 khẩu hiệu Flash Sale đặt tại quầy/standee. Phải nêu đúng tên sản phẩm, giá bán gốc và mức ưu đãi cụ thể." + note,
                "inventory_capital" =>
                    "NHIỆM VỤ: Tối ưu Kế hoạch Nhập hàng & Vốn Lưu động.\n" +
                    "Phân tích lượng vốn đang bị chôn theo từng nhóm hàng, chỉ rõ những mã cần TẠM NGƯNG nhập mới, mã cần giảm định mức tồn kho tối thiểu và phương án xoay vòng vốn nhanh nhất." + note,
                "warehouse_tasks" =>
                    "NHIỆM VỤ: Lập Checklist Công việc Vận hành Kho Ngay Hôm Nay.\n" +
                    "Tạo danh sách việc cần làm theo thứ tự ưu tiên cho thủ kho & nhân viên: đảo kệ theo nguyên tắc FEFO đưa hàng cận date ra trước, kiểm tra cảm quan/bao bì, tách riêng lô hết hạn (<=0 ngày) để lập phiếu xuất hủy/trả NCC." + note,
                _ =>
                    "NHIỆM VỤ: Phân tích & Tư vấn Theo Yêu Cầu Riêng.\n" +
                    "Hãy trả lời trực tiếp, sâu sắc và bám sát dữ liệu thực tế của tập sản phẩm đang lọc." + note
            };
        }

        private static string BuildQuantitativeFallbackAdvice(
            string taskType,
            string? filterSummary,
            string? customPrompt,
            ProductAiAdvisorSummaryDto summary,
            List<(string Sku, string Name, decimal Price, decimal CostPrice, int StockQuantity, int MinStockLevel, DateTime? ExpiryDate, DateTime CreatedAt)> items,
            List<(string Sku, string Name, decimal Price, int SoldQty)> topSellers,
            DateTime todayUtc,
            DateTime nowUtc,
            CultureInfo vi)
        {
            var sb = new StringBuilder();
            var filterLabel = string.IsNullOrWhiteSpace(filterSummary) ? "Tập sản phẩm đang lọc" : filterSummary.Trim();

            sb.AppendLine($"### 📊 Phân tích Định lượng KhoXR ({filterLabel})");
            sb.AppendLine($"- **Tổng quy mô:** {summary.TotalMatchedProducts} mặt hàng | **{summary.TotalStockUnits:N0}** đơn vị tồn kho.");
            sb.AppendLine($"- **Tổng vốn tồn (Giá vốn):** {summary.TotalCostValue.ToString("N0", vi)} đ | **Giá trị bán lẻ niêm yết:** {summary.TotalRetailValue.ToString("N0", vi)} đ.");
            sb.AppendLine($"- **Cảnh báo:** {summary.ExpiredCount} mã đã hết hạn | {summary.ExpiringSoonCount} mã cận date (≤30 ngày) | {summary.LowStockCount} mã tồn thấp.");
            if (!string.IsNullOrWhiteSpace(customPrompt))
            {
                sb.AppendLine($"- **Ghi chú quản lý:** {customPrompt.Trim()}");
            }
            sb.AppendLine();

            if (taskType == "business_clearance")
            {
                sb.AppendLine("### 📈 Đề xuất Xả hàng Bậc thang (Theo dữ liệu thực tế)");
                var urgent = items.Take(8);
                foreach (var it in urgent)
                {
                    decimal discountPct = 0.15m;
                    string reason = $"Lưu kho {(int)Math.Max(0, (nowUtc - it.CreatedAt).TotalDays)} ngày";
                    if (it.ExpiryDate.HasValue)
                    {
                        var days = (int)(it.ExpiryDate.Value.Date - todayUtc).TotalDays;
                        if (days < 0)
                        {
                            discountPct = 0m;
                            reason = $"Đã quá hạn {-days} ngày — KHÔNG BÁN, cần tách lô hủy/trả NCC";
                        }
                        else if (days <= 7)
                        {
                            discountPct = 0.45m;
                            reason = $"Còn {days} ngày hết hạn — xả gấp -45%";
                        }
                        else if (days <= 15)
                        {
                            discountPct = 0.30m;
                            reason = $"Còn {days} ngày hết hạn — giảm sâu -30%";
                        }
                        else if (days <= 30)
                        {
                            discountPct = 0.18m;
                            reason = $"Còn {days} ngày hết hạn — ưu đãi -18%";
                        }
                        else
                        {
                            discountPct = 0.10m;
                            reason = $"Còn {days} ngày — kích cầu nhẹ -10%";
                        }
                    }
                    else
                    {
                        var age = (int)Math.Max(0, (nowUtc - it.CreatedAt).TotalDays);
                        if (age > 180) discountPct = 0.30m;
                        else if (age > 90) discountPct = 0.20m;
                    }

                    var targetPrice = Math.Round(it.Price * (1 - discountPct), 0);
                    var expectedCash = targetPrice * it.StockQuantity;
                    sb.AppendLine($"- **[{it.Sku}] {it.Name}** (Tồn {it.StockQuantity}): {reason}. Giá xả đề xuất: **{targetPrice.ToString("N0", vi)} đ** (thu hồi tối đa ~{expectedCash.ToString("N0", vi)} đ).");
                }
            }
            else if (taskType == "combo_bundling")
            {
                sb.AppendLine("### 🎁 Gợi ý Ghép Combo & Bán chéo");
                if (topSellers.Count > 0)
                {
                    sb.AppendLine("**Nhóm hàng chủ lực bán chạy 60 ngày qua để kéo đơn:**");
                    foreach (var ts in topSellers.Take(5))
                    {
                        sb.AppendLine($"- [{ts.Sku}] {ts.Name} (Đã bán {ts.SoldQty} | Giá {ts.Price.ToString("N0", vi)} đ)");
                    }
                    sb.AppendLine();
                    sb.AppendLine("**Đề xuất cặp Combo nhanh:**");
                    int pairCount = Math.Min(4, Math.Min(items.Count, topSellers.Count));
                    for (int i = 0; i < pairCount; i++)
                    {
                        var slow = items[i];
                        var fast = topSellers[i];
                        var comboSum = fast.Price + slow.Price;
                        var comboPrice = Math.Round(comboSum * 0.85m, 0);
                        sb.AppendLine($"- **Combo #{i + 1}:** Mua [{fast.Sku}] {fast.Name} + [{slow.Sku}] {slow.Name} → Giá Combo **{comboPrice.ToString("N0", vi)} đ** (giảm 15% so với lẻ {comboSum.ToString("N0", vi)} đ).");
                    }
                }
                else
                {
                    sb.AppendLine("- Chưa có đủ dữ liệu đơn hàng 60 ngày gần đây; đề xuất ghép 2 mã tồn cao nhất thành gói mua 1 tặng 1 hoặc giảm 15% khi mua kèm.");
                }
            }
            else if (taskType == "marketing_campaign")
            {
                var lead = items.First();
                var promoPrice = Math.Round(lead.Price * 0.80m, 0);
                sb.AppendLine("### 📣 Mẫu Nội dung Marketing & Flash Sale");
                sb.AppendLine($"- **Bài đăng Facebook:** \"🔥 FLASH SALE KHOXR CUỐI TUẦN! Săn ngay **{lead.Name}** giảm sốc chỉ còn **{promoPrice.ToString("N0", vi)} đ** (giá gốc {lead.Price.ToString("N0", vi)} đ). Số lượng kho chỉ còn {lead.StockQuantity} sản phẩm — chốt đơn ngay!\"");
                sb.AppendLine($"- **Tin nhắn Zalo/SMS:** \"KhoXR tri ân khách hàng: Ưu đãi riêng {summary.TotalMatchedProducts} mặt hàng thiết yếu (nổi bật {lead.Name} chỉ {promoPrice.ToString("N0", vi)} đ). Áp dụng hết tuần này!\"");
                sb.AppendLine($"- **Khẩu hiệu tại quầy:** \"Giá Sốc Tại Kho — Tiết Kiệm Đến 20-30% Hôm Nay!\"");
            }
            else if (taskType == "inventory_capital")
            {
                sb.AppendLine("### 💰 Kế hoạch Tối ưu Vốn Lưu động & Nhập hàng");
                var topCapital = items.OrderByDescending(x => x.CostPrice * x.StockQuantity).Take(6);
                foreach (var it in topCapital)
                {
                    var locked = it.CostPrice * it.StockQuantity;
                    var action = it.StockQuantity > it.MinStockLevel * 2
                        ? "TẠM NGƯNG nhập thêm, ưu tiên đẩy tồn"
                        : "Giữ định mức tối thiểu, chỉ nhập bổ sung khi dưới ngưỡng";
                    sb.AppendLine($"- **[{it.Sku}] {it.Name}:** Vốn chôn **{locked.ToString("N0", vi)} đ** (Tồn {it.StockQuantity} / Min {it.MinStockLevel}) → {action}.");
                }
            }
            else if (taskType == "warehouse_tasks")
            {
                sb.AppendLine("### ✅ Checklist Công việc Kho Hôm Nay (FEFO)");
                sb.AppendLine($"1. **Tách lô quá hạn ({summary.ExpiredCount} mã):** Kiểm tra, dán nhãn 'HÀNG CHỜ XỬ LÝ' và lập phiếu xuất hủy/trả NCC.");
                sb.AppendLine($"2. **Đảo kệ FEFO ({summary.ExpiringSoonCount} mã cận date):** Đưa toàn bộ hàng hạn gần nhất ra mặt trước kệ xuất.");
                sb.AppendLine("3. **Kiểm tra cảm quan & bao bì:** Rà soát 5 mã tồn vốn cao nhất để đảm bảo không ẩm mốc/móp méo.");
                foreach (var it in items.Take(4))
                {
                    sb.AppendLine($"   - Kiểm đếm thực tế [{it.Sku}] {it.Name} (Hệ thống đang ghi: {it.StockQuantity}).");
                }
            }
            else
            {
                sb.AppendLine("### ✍️ Tổng hợp theo Tập Sản phẩm Đang lọc");
                foreach (var it in items.Take(6))
                {
                    sb.AppendLine($"- **[{it.Sku}] {it.Name}**: Tồn {it.StockQuantity} | Giá vốn {it.CostPrice.ToString("N0", vi)} đ | Giá bán {it.Price.ToString("N0", vi)} đ.");
                }
            }

            return sb.ToString();
        }
    }
}
