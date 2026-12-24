using System.Globalization;
using System.Security.Claims;
using KhoBackend.Data;
using KhoBackend.DTOs.Chat;
using KhoBackend.DTOs.Common;
using KhoBackend.Helpers;
using KhoBackend.Services.Implementations.Copilot.Modules;

namespace KhoBackend.Services.Implementations.Copilot
{
    public interface IAiCopilotService
    {
        Task<ServiceResult<ModuleCopilotResponseDto>> AnalyzeModuleAsync(ModuleCopilotRequestDto request, ClaimsPrincipal user);
        Task<ServiceResult<ProductAutoFillResponseDto>> AutoFillProductAsync(ProductAutoFillRequestDto request);
        Task<ServiceResult<RestockDraftSuggestionResponseDto>> SuggestRestockDraftAsync(RestockDraftRequestDto? request, bool isPrivilegedFinancial = true);
        Task<ServiceResult<OrderUpsellResponseDto>> SuggestOrderUpsellAsync(OrderUpsellRequestDto request);
    }

    public class AiCopilotService : IAiCopilotService
    {
        private readonly AppDbContext _context;
        private readonly ILlmGatewayService _llmGateway;
        private readonly IConfiguration? _configuration;

        public AiCopilotService(
            AppDbContext context,
            ILlmGatewayService llmGateway,
            IConfiguration? configuration = null)
        {
            _context = context;
            _llmGateway = llmGateway;
            _configuration = configuration;
        }

        public async Task<ServiceResult<ModuleCopilotResponseDto>> AnalyzeModuleAsync(
            ModuleCopilotRequestDto request,
            ClaimsPrincipal user)
        {
            var module = NormalizeModule(request?.Module);
            var taskType = string.IsNullOrWhiteSpace(request?.TaskType) ? "overview" : request!.TaskType.Trim();
            bool isPrivilegedFinancial = user.IsInRole("Admin") || user.IsInRole("Manager");
            bool anonymizePii = _configuration?.GetValue<bool?>("AiSecurity:AnonymizePiiBeforeExternalCall") ?? true;

            if (module == "security_audit" && !user.IsInRole("Admin"))
            {
                return ServiceResult<ModuleCopilotResponseDto>.Fail(
                    403,
                    "Chỉ Quản trị viên (Admin) mới có quyền phân tích phân hệ Bảo mật & Nhật ký hệ thống.");
            }

            if (module == "reports" && !isPrivilegedFinancial)
            {
                return ServiceResult<ModuleCopilotResponseDto>.Fail(
                    403,
                    "Chỉ Quản trị viên (Admin) hoặc Quản lý (Manager) mới có quyền phân tích báo cáo tài chính tổng hợp.");
            }

            var actorLabel = user.FindFirst(ClaimTypes.Email)?.Value
                ?? user.Identity?.Name
                ?? "Nhân viên";

            var ctx = await BuildModuleContextAsync(
                module,
                taskType,
                request ?? new ModuleCopilotRequestDto(),
                isPrivilegedFinancial,
                anonymizePii);

            var systemInstruction =
                "Bạn là KhoXR AI Copilot — Trợ lý Điều hành Doanh nghiệp & Quản trị Kho thông minh. " +
                "Hãy phân tích trực tiếp bằng tiếng Việt, trình bày Markdown súc tích (tiêu đề ngắn, gạch đầu dòng, số liệu VNĐ chính xác từ SQL Server), không bịa đặt số liệu ngoài dữ liệu được cung cấp.";

            var safeActorLabel = anonymizePii ? PiiMasker.MaskPiiInText(actorLabel) : actorLabel;
            var safeCustomPrompt = string.IsNullOrWhiteSpace(request?.CustomPrompt)
                ? null
                : (anonymizePii ? PiiMasker.MaskPiiInText(request!.CustomPrompt!.Trim()) : request!.CustomPrompt!.Trim());
            var safeFilterSummary = string.IsNullOrWhiteSpace(request?.FilterSummary)
                ? null
                : (anonymizePii ? PiiMasker.MaskPiiInText(request!.FilterSummary!.Trim()) : request!.FilterSummary!.Trim());

            var customNote = string.IsNullOrWhiteSpace(safeCustomPrompt)
                ? string.Empty
                : $"\nYêu cầu riêng của người dùng ({safeActorLabel}): {safeCustomPrompt}";

            var filterLine = string.IsNullOrWhiteSpace(safeFilterSummary)
                ? string.Empty
                : $"\nBộ lọc hiện tại: {safeFilterSummary}";

            var taskInstruction = CopilotTaskInstructions.GetTaskInstruction(module, taskType);
            var userPrompt =
                $"Phân hệ: {module} | Tác vụ: {taskType}{filterLine}{customNote}\n" +
                $"{taskInstruction}\n\n" +
                $"=== TÓM TẮT SỐ LIỆU SQL SERVER ===\n{ctx.MetricsSummary}\n\n" +
                $"=== DỮ LIỆU CHI TIẾT ===\n{ctx.ContextData}";

            var llmResult = await _llmGateway.GenerateAsync(systemInstruction, userPrompt, maxOutputTokens: 1400);

            if (llmResult.Success)
            {
                return ServiceResult<ModuleCopilotResponseDto>.Ok(new ModuleCopilotResponseDto
                {
                    AnalysisMarkdown = llmResult.Content,
                    ContextMetricsSummary = ctx.MetricsSummary,
                    UsedLiveAi = true,
                    ModelUsed = llmResult.ModelUsed,
                    Timestamp = DateTime.UtcNow,
                    QuickActions = ctx.Actions
                });
            }

            var sanitizedFallbackPrompt = string.IsNullOrWhiteSpace(safeCustomPrompt)
                ? null
                : safeCustomPrompt.Replace("#", "", StringComparison.Ordinal).Replace('\r', ' ').Replace('\n', ' ').Trim();

            var fallbackMarkdown = CopilotFallbackAnalyzer.BuildFallbackMarkdown(
                module,
                taskType,
                ctx.MetricsSummary,
                ctx.Bullets,
                sanitizedFallbackPrompt);

            return ServiceResult<ModuleCopilotResponseDto>.Ok(new ModuleCopilotResponseDto
            {
                AnalysisMarkdown = fallbackMarkdown,
                ContextMetricsSummary = ctx.MetricsSummary,
                UsedLiveAi = false,
                ModelUsed = "SQL-Copilot-Fallback",
                Notice = $"Đang dùng bộ phân tích định lượng SQL Server ({llmResult.ErrorMessage ?? "Chưa cấu hình API Key"}). Bấm 'API AI' để thiết lập kết nối LLM.",
                Timestamp = DateTime.UtcNow,
                QuickActions = ctx.Actions
            });
        }

        public Task<ServiceResult<ProductAutoFillResponseDto>> AutoFillProductAsync(ProductAutoFillRequestDto request)
            => ProductAutoFillHelper.AutoFillProductAsync(_context, _llmGateway, request);

        public Task<ServiceResult<RestockDraftSuggestionResponseDto>> SuggestRestockDraftAsync(RestockDraftRequestDto? request, bool isPrivilegedFinancial = true)
            => RestockAndUpsellHelper.SuggestRestockDraftAsync(_context, _llmGateway, request, isPrivilegedFinancial);

        public Task<ServiceResult<OrderUpsellResponseDto>> SuggestOrderUpsellAsync(OrderUpsellRequestDto request)
            => RestockAndUpsellHelper.SuggestOrderUpsellAsync(_context, request);

        private static string NormalizeModule(string? module)
        {
            var m = (module ?? "dashboard").Trim().ToLowerInvariant();
            return m switch
            {
                "dashboard" or "products" or "categories" or "inventory" or "orders"
                    or "customers" or "suppliers" or "reports" or "security_audit" => m,
                _ => "dashboard"
            };
        }

        private Task<CopilotContextResult> BuildModuleContextAsync(
            string module,
            string taskType,
            ModuleCopilotRequestDto req,
            bool isPrivilegedFinancial,
            bool anonymizePii)
        {
            var vi = CultureInfo.GetCultureInfo("vi-VN");
            var nowUtc = DateTime.UtcNow;
            var todayUtc = nowUtc.Date;
            var fromUtc = req.DateFrom?.Date;
            var toUtc = req.DateTo?.Date.AddDays(1);
            var ids = req.EntityIds?.Where(id => id > 0).Distinct().ToList() ?? new List<int>();

            return module switch
            {
                "products" => CatalogAndInventoryCopilotModule.BuildProductsAsync(_context, ids, todayUtc, isPrivilegedFinancial, vi),
                "categories" => CatalogAndInventoryCopilotModule.BuildCategoriesAsync(_context, nowUtc, isPrivilegedFinancial, vi),
                "inventory" => CatalogAndInventoryCopilotModule.BuildInventoryAsync(_context, ids, nowUtc, todayUtc, fromUtc, toUtc, isPrivilegedFinancial, vi),
                "orders" => OrderAndPartnerCopilotModule.BuildOrdersAsync(_context, ids, fromUtc, toUtc, anonymizePii, vi),
                "customers" => OrderAndPartnerCopilotModule.BuildCustomersAsync(_context, ids, taskType, nowUtc, todayUtc, fromUtc, toUtc, anonymizePii, vi),
                "suppliers" => OrderAndPartnerCopilotModule.BuildSuppliersAsync(_context, ids, nowUtc, fromUtc, toUtc, isPrivilegedFinancial, anonymizePii, vi),
                "dashboard" => DashboardAndReportCopilotModule.BuildDashboardAsync(_context, nowUtc, todayUtc, fromUtc, toUtc, isPrivilegedFinancial, vi),
                "security_audit" => SecurityAuditCopilotModule.BuildSecurityAuditAsync(_context, fromUtc, toUtc, anonymizePii),
                _ => DashboardAndReportCopilotModule.BuildReportsAsync(_context, nowUtc, fromUtc, toUtc, vi)
            };
        }
    }
}
