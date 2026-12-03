using KhoBackend.Data;
using KhoBackend.DTOs.Chat;
using KhoBackend.DTOs.Common;
using KhoBackend.Helpers;
using KhoBackend.Models;
using KhoBackend.Services.Implementations.Chat;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace KhoBackend.Services.Implementations
{
    public class AiChatService : IAiChatService
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IAuditLogService _auditLogService;
        private readonly IDataProtectionProvider? _dataProtectionProvider;
        private readonly ILogger<AiChatService>? _logger;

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

        private const string DefaultSystemPrompt =
            "Bạn là Trợ lý AI KhoXR của hệ thống Quản lý Kho & Bán hàng. " +
            "Hãy trả lời thật ngắn gọn, súc tích bằng tiếng Việt (tối đa 5-6 ý ngắn nếu liệt kê), đi thẳng vào số liệu thực tế từ máy chủ, định dạng VNĐ dễ đọc và không tự bịa số liệu.";

        public AiChatService(
            AppDbContext context,
            IConfiguration config,
            IHttpClientFactory httpClientFactory,
            IAuditLogService auditLogService,
            IDataProtectionProvider? dataProtectionProvider = null,
            ILogger<AiChatService>? logger = null)
        {
            _context = context;
            _config = config;
            _httpClientFactory = httpClientFactory;
            _auditLogService = auditLogService;
            _dataProtectionProvider = dataProtectionProvider;
            _logger = logger;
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
                MaskedApiKey = GeminiChatTransport.MaskApiKey(plainKey),
                ApiKey = null,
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
                cfg.ApiKey = AiApiKeyProtector.Protect(_dataProtectionProvider, request.ApiKey);
            else if (!string.IsNullOrWhiteSpace(cfg.ApiKey) && !AiApiKeyProtector.IsProtected(cfg.ApiKey))
                cfg.ApiKey = AiApiKeyProtector.Protect(_dataProtectionProvider, cfg.ApiKey);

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
                MaskedApiKey = GeminiChatTransport.MaskApiKey(plainKey),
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
            var keyToTest = !string.IsNullOrWhiteSpace(request?.ApiKey) ? request.ApiKey.Trim() : UnprotectApiKey(cfg.ApiKey);
            var modelToTest = !string.IsNullOrWhiteSpace(request?.ModelName)
                ? request.ModelName.Trim().Replace("models/", "", StringComparison.OrdinalIgnoreCase)
                : cfg.ModelName;

            if (string.IsNullOrWhiteSpace(keyToTest))
                return ServiceResult<TestAiConnectionResponseDto>.Fail(400, "Chưa có API Key Gemini để kiểm tra.");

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
                    var errMsg = GeminiChatTransport.ExtractGeminiErrorMessage(body) ?? $"HTTP {(int)resp.StatusCode}";
                    return ServiceResult<TestAiConnectionResponseDto>.Ok(new TestAiConnectionResponseDto
                    {
                        Ok = false,
                        Message = $"Kết nối Gemini thất bại: {errMsg}",
                        LatencyMs = sw.ElapsedMilliseconds
                    });
                }

                var availableModels = GeminiChatTransport.ParseAvailableModels(body);
                string? pingReply = null;
                string? activeModel = modelToTest;

                if (request?.PingGenerate == true)
                {
                    var (okPing, text, usedModel, pingErr) = await GeminiChatTransport.CallGeminiWithFallbackAsync(
                        _httpClientFactory, _config, _logger, keyToTest, modelToTest, "Trả lời ngắn gọn 2 từ.", null, "Xin chào");
                    if (okPing) { pingReply = text; activeModel = usedModel; }
                    else { pingReply = $"Cảnh báo ping model: {pingErr}"; }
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

        public async Task<ServiceResult<ChatAskResponseDto>> AskAsync(ChatAskRequestDto request, string actorLabel, bool isAdmin)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Message))
                return ServiceResult<ChatAskResponseDto>.Fail(400, "Nội dung câu hỏi không được để trống.");

            var cfg = await GetOrCreateConfigAsync();
            if (!cfg.IsEnabled)
                return ServiceResult<ChatAskResponseDto>.Fail(503, "Trợ lý AI Chatbot hiện đang được tắt bởi Quản trị viên.");

            var plainKey = UnprotectApiKey(cfg.ApiKey);
            if (string.IsNullOrWhiteSpace(plainKey))
                return ServiceResult<ChatAskResponseDto>.Fail(400, "Chưa cấu hình API Key Gemini trên máy chủ. Vui lòng vào Quản lý API để thiết lập.");

            var trimmedMsg = request.Message.Trim();
            var anonymizePii = _config.GetValue<bool?>("AiSecurity:AnonymizePiiBeforeExternalCall") ?? true;
            var (contextText, snapshotStats) = await WarehouseChatContextBuilder.GetCachedWarehouseContextAsync(_context, isAdmin, anonymizePii);

            var customInstruction = string.IsNullOrWhiteSpace(cfg.SystemPrompt) ? DefaultSystemPrompt : cfg.SystemPrompt.Trim();
            var isShortGreeting = trimmedMsg.Length <= 15 &&
                (trimmedMsg.Equals("hi", StringComparison.OrdinalIgnoreCase) ||
                 trimmedMsg.Equals("hello", StringComparison.OrdinalIgnoreCase) ||
                 trimmedMsg.Equals("chào", StringComparison.OrdinalIgnoreCase) ||
                 trimmedMsg.Equals("xin chào", StringComparison.OrdinalIgnoreCase));

            var effectiveContext = isShortGreeting ? string.Join("\n", contextText.Split('\n').Take(8)) : contextText;
            var fullSystemInstruction =
                $"{customInstruction}\n" +
                $"Người hỏi: {actorLabel} ({(isAdmin ? "Admin" : "NV")}) | Giờ VN: {DateTime.UtcNow.AddHours(7):dd/MM/yyyy HH:mm}.\n" +
                $"=== DỮ LIỆU MÁY CHỦ KHOXR ===\n{effectiveContext}";

            var (success, replyText, usedModel, errorMessage) = await GeminiChatTransport.CallGeminiWithFallbackAsync(
                _httpClientFactory, _config, _logger, plainKey, cfg.ModelName, fullSystemInstruction, request.History, trimmedMsg);

            if (!success)
                return ServiceResult<ChatAskResponseDto>.Fail(502, errorMessage ?? "Không thể nhận phản hồi từ Gemini API.");

            return ServiceResult<ChatAskResponseDto>.Ok(new ChatAskResponseDto
            {
                Reply = replyText,
                ModelUsed = usedModel,
                Timestamp = DateTime.UtcNow,
                Stats = snapshotStats
            });
        }

        public async Task<ServiceResult<ProductAiAdvisorResponseDto>> AdviseProductsAsync(ProductAiAdvisorRequestDto request, string actorLabel, bool isAdmin)
        {
            var distinctIds = request?.ProductIds?.Where(id => id > 0).Distinct().ToList() ?? new List<int>();
            if (distinctIds.Count == 0)
                return ServiceResult<ProductAiAdvisorResponseDto>.Fail(400, "Vui lòng chọn hoặc lọc ít nhất 1 sản phẩm để AI phân tích.");

            var taskType = ProductAiAdvisorHelper.NormalizeTaskType(request!.TaskType);
            var vi = CultureInfo.GetCultureInfo("vi-VN");
            var nowUtc = DateTime.UtcNow;
            var todayUtc = nowUtc.Date;

            var catMap = await _context.Categories.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name);
            var matchedProducts = await _context.Products.AsNoTracking()
                .Where(p => distinctIds.Contains(p.Id))
                .Select(p => new { p.Id, p.Sku, p.Name, p.CategoryId, p.Price, p.CostPrice, p.StockQuantity, p.MinStockLevel, p.ExpiryDate, p.CreatedAt })
                .ToListAsync();

            if (matchedProducts.Count == 0)
                return ServiceResult<ProductAiAdvisorResponseDto>.Fail(404, "Không tìm thấy sản phẩm nào khớp với danh sách ID đã gửi.");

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
                TotalStockUnits = matchedProducts.Sum(p => p.StockQuantity),
                TotalCostValue = matchedProducts.Sum(p => p.CostPrice * p.StockQuantity),
                TotalRetailValue = matchedProducts.Sum(p => p.Price * p.StockQuantity),
                ExpiredCount = matchedProducts.Count(p => p.ExpiryDate.HasValue && p.ExpiryDate.Value.Date < todayUtc),
                ExpiringSoonCount = matchedProducts.Count(p => p.ExpiryDate.HasValue && p.ExpiryDate.Value.Date >= todayUtc && (p.ExpiryDate.Value.Date - todayUtc).TotalDays <= 30),
                LowStockCount = matchedProducts.Count(p => p.StockQuantity <= p.MinStockLevel)
            };

            var topSellers = new List<(string Sku, string Name, decimal Price, int SoldQty)>();
            if (taskType == "combo_bundling")
            {
                var sinceUtc = nowUtc.AddDays(-60);
                var topSellerRows = await _context.OrderItems.AsNoTracking()
                    .Where(oi => oi.Order != null && oi.Order.OrderDate >= sinceUtc && oi.Order.Status != "Cancelled")
                    .GroupBy(oi => oi.ProductId)
                    .Select(g => new { ProductId = g.Key, SoldQty = g.Sum(x => x.Quantity) })
                    .OrderByDescending(x => x.SoldQty)
                    .Take(10)
                    .ToListAsync();
                var sellerMap = await _context.Products.AsNoTracking()
                    .Where(p => topSellerRows.Select(x => x.ProductId).Contains(p.Id))
                    .Select(p => new { p.Id, p.Sku, p.Name, p.Price })
                    .ToDictionaryAsync(p => p.Id);
                topSellers.AddRange(topSellerRows.Where(r => sellerMap.ContainsKey(r.ProductId)).Select(r => (sellerMap[r.ProductId].Sku, sellerMap[r.ProductId].Name, sellerMap[r.ProductId].Price, r.SoldQty)));
            }

            var sbContext = new StringBuilder();
            sbContext.AppendLine($"Thời gian VN: {nowUtc.AddHours(7):dd/MM/yyyy HH:mm} | Người yêu cầu: {actorLabel} ({(isAdmin ? "Admin/Manager" : "NV")})");
            sbContext.AppendLine($"Điều kiện lọc: {(string.IsNullOrWhiteSpace(request.FilterContextSummary) ? "Tập sản phẩm đang chọn" : request.FilterContextSummary.Trim())}");
            var summaryCapPart = isAdmin ? $" | Tổng vốn tồn: {summaryDto.TotalCostValue.ToString("N0", vi)} đ" : string.Empty;
            sbContext.AppendLine($"Tổng quan toàn bộ {matchedProducts.Count} mã: {summaryDto.TotalStockUnits:N0} đơn vị tồn{summaryCapPart} | Tổng giá trị bán: {summaryDto.TotalRetailValue.ToString("N0", vi)} đ | Hết hạn: {summaryDto.ExpiredCount} | Cận date <=30d: {summaryDto.ExpiringSoonCount} | Tồn thấp: {summaryDto.LowStockCount}");
            sbContext.AppendLine($"Chi tiết {topProducts.Count} mã trọng tâm:");

            foreach (var p in topProducts)
            {
                var catName = catMap.TryGetValue(p.CategoryId, out var cn) ? cn : "Khác";
                var shelfInfo = p.ExpiryDate.HasValue
                    ? $"HSD:{p.ExpiryDate.Value:dd/MM/yyyy} (còn {(int)(p.ExpiryDate.Value.Date - todayUtc).TotalDays} ngày)"
                    : $"Lưu kho {(int)Math.Max(0, (nowUtc - p.CreatedAt).TotalDays)} ngày";
                var costCols = isAdmin ? $" | Giá vốn: {p.CostPrice.ToString("N0", vi)}đ | Vốn chôn: {(p.CostPrice * p.StockQuantity).ToString("N0", vi)}đ" : string.Empty;
                sbContext.AppendLine($"- [{p.Sku}] {p.Name} ({catName}) | Tồn: {p.StockQuantity} (Min {p.MinStockLevel}){costCols} | Giá bán: {p.Price.ToString("N0", vi)}đ | {shelfInfo}");
            }

            if (topSellers.Count > 0)
            {
                sbContext.AppendLine("Top sản phẩm bán chạy 60 ngày qua (từ SQL Server Orders):");
                foreach (var ts in topSellers)
                    sbContext.AppendLine($"- [{ts.Sku}] {ts.Name} | Giá bán: {ts.Price.ToString("N0", vi)}đ | Đã bán 60d: {ts.SoldQty}");
            }

            var userPrompt = $"{ProductAiAdvisorHelper.BuildAdvisorTaskInstruction(taskType, request.CustomPrompt)}\n\n=== DỮ LIỆU TẬP SẢN PHẨM ĐANG LỌC ===\n{sbContext}";
            var cfg = await GetOrCreateConfigAsync();
            var plainKey = UnprotectApiKey(cfg.ApiKey);
            var itemTuples = topProducts.Select(p => (p.Sku, p.Name, p.Price, p.CostPrice, p.StockQuantity, p.MinStockLevel, p.ExpiryDate, p.CreatedAt)).ToList();

            if (cfg.IsEnabled && !string.IsNullOrWhiteSpace(plainKey))
            {
                const string sysInstr = "Bạn là Cố vấn Chiến lược Kinh doanh & Vận hành Kho cấp cao của hệ thống KhoXR. Trả lời bằng tiếng Việt rõ ràng, có cấu trúc Markdown (tiêu đề ngắn, gạch đầu dòng, con số cụ thể từ dữ liệu SQL Server được cung cấp, đơn vị VNĐ). Không bịa đặt mã SKU hoặc số liệu ngoài ngữ cảnh.";
                var (success, replyText, usedModel, errorMessage) = await GeminiChatTransport.CallGeminiWithFallbackAsync(
                    _httpClientFactory, _config, _logger, plainKey, cfg.ModelName, sysInstr, null, userPrompt, maxOutputTokens: 1400);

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

                return ServiceResult<ProductAiAdvisorResponseDto>.Ok(new ProductAiAdvisorResponseDto
                {
                    Advice = ProductAiAdvisorHelper.BuildQuantitativeFallbackAdvice(taskType, request.FilterContextSummary, request.CustomPrompt, summaryDto, itemTuples, topSellers, todayUtc, nowUtc, vi, isAdmin),
                    TaskType = taskType,
                    ModelUsed = "SQL-Quant-Fallback",
                    UsedFallback = true,
                    Notice = $"Không thể kết nối Gemini ({errorMessage ?? "lỗi mạng/API"}). Đã tự động tạo bản phân tích định lượng từ SQL Server. Admin có thể kiểm tra lại API Key tại Cài đặt AI.",
                    Timestamp = DateTime.UtcNow,
                    Summary = summaryDto
                });
            }

            return ServiceResult<ProductAiAdvisorResponseDto>.Ok(new ProductAiAdvisorResponseDto
            {
                Advice = ProductAiAdvisorHelper.BuildQuantitativeFallbackAdvice(taskType, request.FilterContextSummary, request.CustomPrompt, summaryDto, itemTuples, topSellers, todayUtc, nowUtc, vi, isAdmin),
                TaskType = taskType,
                ModelUsed = "SQL-Quant-Fallback",
                UsedFallback = true,
                Notice = !cfg.IsEnabled
                    ? "Trợ lý AI đang tắt. Đã tạo bản phân tích định lượng từ SQL Server; Admin có thể bật lại trong Cài đặt API AI."
                    : "Chưa cấu hình API Key Gemini. Đã tạo bản phân tích định lượng từ SQL Server; Admin có thể nhập API Key tại Cài đặt API AI để dùng Gemini.",
                Timestamp = DateTime.UtcNow,
                Summary = summaryDto
            });
        }

        private async Task<AiApiConfig> GetOrCreateConfigAsync()
        {
            var cfg = await _context.AiApiConfigs.OrderBy(c => c.Id).FirstOrDefaultAsync();
            if (cfg != null) return cfg;

            cfg = new AiApiConfig
            {
                ProviderName = "Gemini",
                ApiKey = AiApiKeyProtector.Protect(_dataProtectionProvider, _config["Gemini:ApiKey"]),
                ModelName = _config["Gemini:DefaultModel"] ?? "gemini-3.5-flash",
                IsEnabled = true,
                SystemPrompt = DefaultSystemPrompt,
                UpdatedAt = DateTime.UtcNow,
                UpdatedBy = "System"
            };
            _context.AiApiConfigs.Add(cfg);
            await _context.SaveChangesAsync();
            return cfg;
        }
    }
}
