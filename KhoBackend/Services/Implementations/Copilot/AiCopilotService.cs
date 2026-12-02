using System.Globalization;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using KhoBackend.Data;
using KhoBackend.DTOs.Chat;
using KhoBackend.DTOs.Common;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations.Copilot
{
    public interface IAiCopilotService
    {
        Task<ServiceResult<ModuleCopilotResponseDto>> AnalyzeModuleAsync(ModuleCopilotRequestDto request, ClaimsPrincipal user);
        Task<ServiceResult<ProductAutoFillResponseDto>> AutoFillProductAsync(ProductAutoFillRequestDto request);
        Task<ServiceResult<RestockDraftSuggestionResponseDto>> SuggestRestockDraftAsync(RestockDraftRequestDto? request);
        Task<ServiceResult<OrderUpsellResponseDto>> SuggestOrderUpsellAsync(OrderUpsellRequestDto request);
    }

    public class AiCopilotService : IAiCopilotService
    {
        private readonly AppDbContext _context;
        private readonly ILlmGatewayService _llmGateway;

        public AiCopilotService(AppDbContext context, ILlmGatewayService llmGateway)
        {
            _context = context;
            _llmGateway = llmGateway;
        }

        public async Task<ServiceResult<ModuleCopilotResponseDto>> AnalyzeModuleAsync(
            ModuleCopilotRequestDto request,
            ClaimsPrincipal user)
        {
            var module = NormalizeModule(request?.Module);
            var taskType = string.IsNullOrWhiteSpace(request?.TaskType) ? "overview" : request!.TaskType.Trim();

            if (module == "security_audit" && !user.IsInRole("Admin"))
            {
                return ServiceResult<ModuleCopilotResponseDto>.Fail(
                    403,
                    "Chỉ Quản trị viên (Admin) mới có quyền phân tích phân hệ Bảo mật & Nhật ký hệ thống.");
            }

            var actorLabel = user.FindFirst(ClaimTypes.Email)?.Value
                ?? user.Identity?.Name
                ?? "Nhân viên";

            var (metricsSummary, contextDataText, detailBullets, quickActions) =
                await BuildModuleContextAsync(module, taskType, request ?? new ModuleCopilotRequestDto());

            var systemInstruction =
                "Bạn là KhoXR AI Copilot — Trợ lý Điều hành Doanh nghiệp & Quản trị Kho thông minh. " +
                "Hãy phân tích trực tiếp bằng tiếng Việt, trình bày Markdown súc tích (tiêu đề ngắn, gạch đầu dòng, số liệu VNĐ chính xác từ SQL Server), không bịa đặt số liệu ngoài dữ liệu được cung cấp.";

            var customNote = string.IsNullOrWhiteSpace(request?.CustomPrompt)
                ? string.Empty
                : $"\nYêu cầu riêng của người dùng ({actorLabel}): {request!.CustomPrompt!.Trim()}";

            var filterLine = string.IsNullOrWhiteSpace(request?.FilterSummary)
                ? string.Empty
                : $"\nBộ lọc hiện tại: {request!.FilterSummary!.Trim()}";

            var taskInstruction = GetTaskInstruction(module, taskType);
            var userPrompt =
                $"Phân hệ: {module} | Tác vụ: {taskType}{filterLine}{customNote}\n" +
                $"{taskInstruction}\n\n" +
                $"=== TÓM TẮT SỐ LIỆU SQL SERVER ===\n{metricsSummary}\n\n" +
                $"=== DỮ LIỆU CHI TIẾT ===\n{contextDataText}";

            var llmResult = await _llmGateway.GenerateAsync(systemInstruction, userPrompt, maxOutputTokens: 1400);

            if (llmResult.Success)
            {
                return ServiceResult<ModuleCopilotResponseDto>.Ok(new ModuleCopilotResponseDto
                {
                    AnalysisMarkdown = llmResult.Content,
                    ContextMetricsSummary = metricsSummary,
                    UsedLiveAi = true,
                    ModelUsed = llmResult.ModelUsed,
                    Timestamp = DateTime.UtcNow,
                    QuickActions = quickActions
                });
            }

            var fallbackMarkdown = CopilotFallbackAnalyzer.BuildFallbackMarkdown(
                module,
                taskType,
                metricsSummary,
                detailBullets,
                request?.CustomPrompt);

            return ServiceResult<ModuleCopilotResponseDto>.Ok(new ModuleCopilotResponseDto
            {
                AnalysisMarkdown = fallbackMarkdown,
                ContextMetricsSummary = metricsSummary,
                UsedLiveAi = false,
                ModelUsed = "SQL-Copilot-Fallback",
                Notice = $"Đang dùng bộ phân tích định lượng SQL Server ({llmResult.ErrorMessage ?? "Chưa cấu hình API Key"}). Bấm 'API AI' để thiết lập kết nối LLM.",
                Timestamp = DateTime.UtcNow,
                QuickActions = quickActions
            });
        }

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

        private async Task<(string MetricsSummary, string ContextData, List<string> Bullets, List<CopilotQuickActionDto> Actions)>
            BuildModuleContextAsync(string module, string taskType, ModuleCopilotRequestDto req)
        {
            var vi = CultureInfo.GetCultureInfo("vi-VN");
            var nowUtc = DateTime.UtcNow;
            var todayUtc = nowUtc.Date;
            var fromUtc = req.DateFrom?.Date;
            var toUtc = req.DateTo?.Date.AddDays(1);
            var ids = req.EntityIds?.Where(id => id > 0).Distinct().ToList() ?? new List<int>();

            switch (module)
            {
                case "products":
                {
                    var query = _context.Products.AsNoTracking().AsQueryable();
                    if (ids.Count > 0) query = query.Where(p => ids.Contains(p.Id));
                    var items = await query.Select(p => new
                    {
                        p.Id, p.Sku, p.Name, p.Price, p.CostPrice, p.StockQuantity, p.MinStockLevel, p.ExpiryDate, p.CreatedAt
                    }).ToListAsync();

                    var totalUnits = items.Sum(x => x.StockQuantity);
                    decimal totalCost = items.Sum(x => x.CostPrice * x.StockQuantity);
                    decimal totalRetail = items.Sum(x => x.Price * x.StockQuantity);
                    int lowCount = items.Count(x => x.StockQuantity <= x.MinStockLevel);
                    int expCount = items.Count(x => x.ExpiryDate.HasValue && x.ExpiryDate.Value.Date <= todayUtc.AddDays(30));

                    var summary = $"{items.Count} SP | Tổng tồn: {totalUnits:N0} | Vốn tồn: {CopilotFallbackAnalyzer.FormatVnd(totalCost, vi)} | Bán lẻ: {CopilotFallbackAnalyzer.FormatVnd(totalRetail, vi)} | Tồn thấp: {lowCount} | Cận/hết hạn: {expCount}";
                    var top = items.OrderByDescending(x => x.CostPrice * x.StockQuantity).Take(25).ToList();
                    var sb = new StringBuilder();
                    var bullets = new List<string>();
                    foreach (var p in top)
                    {
                        var line = $"[{p.Sku}] {p.Name} | Tồn: {p.StockQuantity} (Min {p.MinStockLevel}) | Vốn: {p.CostPrice.ToString("N0", vi)}đ | Bán: {p.Price.ToString("N0", vi)}đ";
                        sb.AppendLine("- " + line);
                        if (bullets.Count < 5) bullets.Add(line);
                    }
                    var actions = new List<CopilotQuickActionDto>
                    {
                        new() { ActionType = "filter_low_stock", Label = "Lọc hàng tồn thấp", PayloadJson = JsonSerializer.Serialize(new { stockStatus = "low_stock" }) },
                        new() { ActionType = "sort_fefo", Label = "Sắp xếp FEFO", PayloadJson = JsonSerializer.Serialize(new { sortBy = "fefo_asc" }) }
                    };
                    return (summary, sb.ToString(), bullets, actions);
                }

                case "orders":
                {
                    var query = _context.Orders.AsNoTracking()
                        .Include(o => o.Customer)
                        .Include(o => o.OrderItems)
                        .ThenInclude(oi => oi.Product)
                        .AsQueryable();
                    if (ids.Count > 0) query = query.Where(o => ids.Contains(o.Id));
                    if (fromUtc.HasValue) query = query.Where(o => o.OrderDate >= fromUtc.Value);
                    if (toUtc.HasValue) query = query.Where(o => o.OrderDate < toUtc.Value);

                    var orders = await query.OrderByDescending(o => o.OrderDate).Take(120).ToListAsync();
                    var active = orders.Where(o => !string.Equals(o.Status, "CANCELLED", StringComparison.OrdinalIgnoreCase)).ToList();
                    var cancelledCount = orders.Count - active.Count;
                    decimal revenue = active.Sum(o => o.TotalAmount);
                    decimal paid = active.Sum(o => o.PaidAmount);
                    decimal debt = active.Sum(o => Math.Max(0m, o.TotalAmount - o.PaidAmount));
                    decimal aov = active.Count > 0 ? Math.Round(revenue / active.Count, 0) : 0m;
                    int pendingCount = active.Count(o => string.Equals(o.Status, "PENDING", StringComparison.OrdinalIgnoreCase));
                    int processingCount = active.Count(o => string.Equals(o.Status, "PROCESSING", StringComparison.OrdinalIgnoreCase));

                    var summary = $"{orders.Count} đơn | Doanh thu: {CopilotFallbackAnalyzer.FormatVnd(revenue, vi)} | AOV: {CopilotFallbackAnalyzer.FormatVnd(aov, vi)} | Công nợ: {CopilotFallbackAnalyzer.FormatVnd(debt, vi)} | Chờ/Chuẩn bị: {pendingCount + processingCount} | Hủy: {cancelledCount}";
                    var sb = new StringBuilder();
                    var bullets = new List<string>();
                    foreach (var o in orders.OrderByDescending(x => x.Status == "PENDING" || x.Status == "PROCESSING").ThenByDescending(x => x.TotalAmount).Take(25))
                    {
                        var oDebt = Math.Max(0m, o.TotalAmount - o.PaidAmount);
                        var hasPerishable = o.OrderItems.Any(oi => oi.Product?.ExpiryDate != null);
                        var line = $"Đơn #{o.Id} ({o.Status}) | Ngày {o.OrderDate.AddHours(7):dd/MM} | KH: {o.Customer?.Name ?? "Khách lẻ"} ({o.Customer?.Phone ?? "--"}) | Tổng: {o.TotalAmount.ToString("N0", vi)}đ | Nợ: {oDebt.ToString("N0", vi)}đ" +
                                   (hasPerishable ? " | Có hàng HSD" : "");
                        sb.AppendLine("- " + line);
                        if (bullets.Count < 5) bullets.Add(line);
                    }
                    var actions = new List<CopilotQuickActionDto>
                    {
                        new() { ActionType = "filter_pending_orders", Label = "Xem đơn PENDING", PayloadJson = JsonSerializer.Serialize(new { status = "PENDING" }) },
                        new() { ActionType = "filter_debt_orders", Label = "Xem đơn còn nợ", PayloadJson = JsonSerializer.Serialize(new { hasDebt = true }) }
                    };
                    return (summary, sb.ToString(), bullets, actions);
                }

                case "inventory":
                {
                    var since30Utc = nowUtc.AddDays(-30);
                    var sold30Rows = await _context.OrderItems.AsNoTracking()
                        .Where(oi => oi.Order != null && oi.Order.OrderDate >= since30Utc && oi.Order.Status != "CANCELLED")
                        .GroupBy(oi => oi.ProductId)
                        .Select(g => new { ProductId = g.Key, Qty = g.Sum(x => x.Quantity) })
                        .ToListAsync();
                    var outTx30Rows = await _context.InventoryTransactions.AsNoTracking()
                        .Where(t => t.Type == "OUT" && t.TransactionDate >= since30Utc)
                        .GroupBy(t => t.ProductId)
                        .Select(g => new { ProductId = g.Key, Qty = g.Sum(x => Math.Abs(x.Quantity)) })
                        .ToListAsync();

                    var soldMap = sold30Rows.ToDictionary(x => x.ProductId, x => x.Qty);
                    var outTxMap = outTx30Rows.ToDictionary(x => x.ProductId, x => x.Qty);

                    var allProducts = await _context.Products.AsNoTracking()
                        .Select(p => new { p.Id, p.Sku, p.Name, p.StockQuantity, p.MinStockLevel, p.CostPrice, p.Price, p.ExpiryDate })
                        .ToListAsync();

                    var query = _context.InventoryVouchers.AsNoTracking().AsQueryable();
                    if (ids.Count > 0) query = query.Where(v => ids.Contains(v.Id));
                    if (fromUtc.HasValue) query = query.Where(v => v.VoucherDate >= fromUtc.Value);
                    if (toUtc.HasValue) query = query.Where(v => v.VoucherDate < toUtc.Value);

                    var vouchers = await query.OrderByDescending(v => v.VoucherDate).Take(100).ToListAsync();
                    decimal totalIn = vouchers.Where(v => v.Type == "IN").Sum(v => v.TotalAmount);
                    decimal totalOut = vouchers.Where(v => v.Type == "OUT").Sum(v => v.TotalAmount);
                    int adjustCount = vouchers.Count(v => v.Type == "ADJUST");

                    var supplyList = allProducts.Select(p =>
                    {
                        var qty30 = Math.Max(soldMap.GetValueOrDefault(p.Id, 0), outTxMap.GetValueOrDefault(p.Id, 0));
                        decimal avgDaily = qty30 / 30m;
                        decimal daysSupply = avgDaily > 0m ? Math.Round(p.StockQuantity / avgDaily, 1) : (p.StockQuantity <= p.MinStockLevel ? 0m : 999m);
                        return new { p.Id, p.Sku, p.Name, p.StockQuantity, p.MinStockLevel, p.CostPrice, p.ExpiryDate, avgDaily, daysSupply };
                    }).OrderBy(x => x.daysSupply).ThenBy(x => x.StockQuantity).ToList();

                    int urgentRestock = supplyList.Count(x => x.StockQuantity <= x.MinStockLevel || x.daysSupply <= 14m);
                    int expiringCount = allProducts.Count(p => p.ExpiryDate.HasValue && p.ExpiryDate.Value.Date <= todayUtc.AddDays(30));

                    var summary = $"{vouchers.Count} phiếu kho | Nhập: {CopilotFallbackAnalyzer.FormatVnd(totalIn, vi)} | Xuất: {CopilotFallbackAnalyzer.FormatVnd(totalOut, vi)} | Điều chỉnh: {adjustCount} | Cần nhập gấp: {urgentRestock} SP | Cận hạn: {expiringCount} SP";
                    var sb = new StringBuilder();
                    var bullets = new List<string>();
                    sb.AppendLine("Top mặt hàng theo tốc độ tiêu thụ 30 ngày & Days of Supply:");
                    foreach (var item in supplyList.Take(15))
                    {
                        var line = $"[{item.Sku}] {item.Name} | Tồn: {item.StockQuantity} (Min {item.MinStockLevel}) | Bán/ngày: {item.avgDaily:F2} | Đủ bán: {(item.daysSupply >= 999m ? "Chậm" : item.daysSupply + " ngày")}";
                        sb.AppendLine("- " + line);
                        if (bullets.Count < 4) bullets.Add(line);
                    }
                    sb.AppendLine("Phiếu kho trong kỳ:");
                    foreach (var v in vouchers.Take(12))
                    {
                        var vLine = $"Phiếu {v.VoucherNumber} ({v.Type}) | {v.VoucherDate.AddHours(7):dd/MM} | Đối tác: {v.PartnerName ?? "--"} | SL: {v.TotalQuantity} | {v.TotalAmount.ToString("N0", vi)}đ";
                        sb.AppendLine("- " + vLine);
                    }
                    var actions = new List<CopilotQuickActionDto>
                    {
                        new() { ActionType = "create_restock_draft", Label = "✨ Lập nháp Phiếu Nhập từ AI", PayloadJson = "{}" },
                        new() { ActionType = "filter_vouchers_in", Label = "Lọc phiếu Nhập", PayloadJson = JsonSerializer.Serialize(new { type = "IN" }) },
                        new() { ActionType = "filter_vouchers_out", Label = "Lọc phiếu Xuất", PayloadJson = JsonSerializer.Serialize(new { type = "OUT" }) }
                    };
                    return (summary, sb.ToString(), bullets, actions);
                }

                case "customers":
                {
                    var custQuery = _context.Customers.AsNoTracking().AsQueryable();
                    if (ids.Count > 0) custQuery = custQuery.Where(c => ids.Contains(c.Id));
                    var customers = await custQuery.ToListAsync();
                    var custIds = customers.Select(c => c.Id).ToHashSet();

                    var orderQuery = _context.Orders.AsNoTracking()
                        .Include(o => o.OrderItems)
                        .ThenInclude(oi => oi.Product)
                        .Where(o => o.Status != "CANCELLED" && custIds.Contains(o.CustomerId));
                    if (fromUtc.HasValue) orderQuery = orderQuery.Where(o => o.OrderDate >= fromUtc.Value);
                    if (toUtc.HasValue) orderQuery = orderQuery.Where(o => o.OrderDate < toUtc.Value);

                    var validOrders = await orderQuery.ToListAsync();
                    var categories = await _context.Categories.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name);

                    int vipCount = 0, activeCount = 0, dormantCount = 0, newCount = 0;
                    decimal totalSpendAll = 0m, totalDebtAll = 0m;
                    var sb = new StringBuilder();
                    var bullets = new List<string>();

                    var custStats = customers.Select(c =>
                    {
                        var cOrders = validOrders.Where(o => o.CustomerId == c.Id).OrderByDescending(o => o.OrderDate).ToList();
                        decimal spend = cOrders.Count > 0 ? cOrders.Sum(o => o.TotalAmount) : c.TotalPurchased;
                        decimal debt = cOrders.Sum(o => Math.Max(0m, o.TotalAmount - o.PaidAmount));
                        decimal aov = cOrders.Count > 0 ? Math.Round(spend / cOrders.Count, 0) : 0m;
                        DateTime? lastOrder = cOrders.FirstOrDefault()?.OrderDate;
                        int? daysInactive = lastOrder.HasValue ? (int)Math.Max(0, (nowUtc - lastOrder.Value).TotalDays) : null;

                        var topCats = cOrders
                            .SelectMany(o => o.OrderItems)
                            .Where(oi => oi.Product != null)
                            .GroupBy(oi => oi.Product!.CategoryId)
                            .OrderByDescending(g => g.Sum(x => x.Quantity))
                            .Take(2)
                            .Select(g => categories.GetValueOrDefault(g.Key, "Khác"))
                            .ToList();

                        var topProds = cOrders
                            .SelectMany(o => o.OrderItems)
                            .Where(oi => oi.Product != null)
                            .GroupBy(oi => oi.Product!.Name)
                            .OrderByDescending(g => g.Sum(x => x.Quantity))
                            .Take(3)
                            .Select(g => $"{g.Key} ({g.Sum(x => x.Quantity)})")
                            .ToList();

                        string segment;
                        if (cOrders.Count == 0 && spend <= 0m) segment = "Chưa phát sinh đơn";
                        else if (daysInactive.HasValue && daysInactive.Value > 30) { segment = "Ngủ đông > 30 ngày"; dormantCount++; }
                        else if (spend >= 10000000m || cOrders.Count >= 5) { segment = "Khách VIP chủ lực"; vipCount++; }
                        else if (cOrders.Count == 1) { segment = "Khách mới 1 đơn"; newCount++; }
                        else { segment = "Khách mua đều"; activeCount++; }

                        totalSpendAll += spend;
                        totalDebtAll += debt;
                        return new { Customer = c, cOrders.Count, spend, debt, aov, daysInactive, segment, topCats, topProds };
                    })
                    .OrderByDescending(x => x.spend)
                    .ToList();

                    var summary = $"{customers.Count} KH (VIP: {vipCount} | Mua đều: {activeCount} | Ngủ đông >30d: {dormantCount} | Mới: {newCount}) | Doanh số: {CopilotFallbackAnalyzer.FormatVnd(totalSpendAll, vi)} | Công nợ: {CopilotFallbackAnalyzer.FormatVnd(totalDebtAll, vi)}";

                    foreach (var cs in custStats.Take(20))
                    {
                        var recencyStr = cs.daysInactive.HasValue ? $"{cs.daysInactive.Value} ngày chưa mua lại" : "Chưa có đơn trong kỳ";
                        var line = $"[{cs.segment}] {cs.Customer.Name} ({cs.Customer.Phone}) | {cs.Count} đơn | Chi tiêu: {cs.spend.ToString("N0", vi)}đ | AOV: {cs.aov.ToString("N0", vi)}đ | Nợ: {cs.debt.ToString("N0", vi)}đ | {recencyStr}" +
                                   (cs.topProds.Count > 0 ? $" | Hay mua: {string.Join(", ", cs.topProds)}" : "");
                        sb.AppendLine("- " + line);
                        if (bullets.Count < 5) bullets.Add(line);
                    }

                    if (customers.Count == 1 || taskType == "single_customer_pitch")
                    {
                        var pitchProds = await _context.Products.AsNoTracking()
                            .Where(p => p.StockQuantity > 0 && (p.ExpiryDate == null || p.ExpiryDate >= todayUtc))
                            .OrderByDescending(p => p.StockQuantity)
                            .Take(8)
                            .Select(p => new { p.Sku, p.Name, p.Price, p.StockQuantity })
                            .ToListAsync();
                        sb.AppendLine("Sản phẩm sẵn kho gợi ý chào bán hôm nay:");
                        foreach (var pp in pitchProds)
                        {
                            sb.AppendLine($"  * [{pp.Sku}] {pp.Name} | Giá: {pp.Price.ToString("N0", vi)}đ | Tồn: {pp.StockQuantity}");
                        }
                    }

                    return (summary, sb.ToString(), bullets, new List<CopilotQuickActionDto>());
                }

                case "suppliers":
                {
                    var supQuery = _context.Suppliers.AsNoTracking().AsQueryable();
                    if (ids.Count > 0) supQuery = supQuery.Where(s => ids.Contains(s.Id));
                    var suppliers = await supQuery.ToListAsync();
                    var supIds = suppliers.Select(s => s.Id).ToHashSet();

                    var voucherQuery = _context.InventoryVouchers.AsNoTracking()
                        .Where(v => v.Type == "IN" && v.SupplierId != null && supIds.Contains(v.SupplierId.Value));
                    if (fromUtc.HasValue) voucherQuery = voucherQuery.Where(v => v.VoucherDate >= fromUtc.Value);
                    if (toUtc.HasValue) voucherQuery = voucherQuery.Where(v => v.VoucherDate < toUtc.Value);

                    var vouchers = await voucherQuery
                        .Include(v => v.Items)
                        .ThenInclude(i => i.Product)
                        .ToListAsync();

                    var since30Utc = nowUtc.AddDays(-30);
                    var sold30Map = (await _context.OrderItems.AsNoTracking()
                        .Where(oi => oi.Order != null && oi.Order.OrderDate >= since30Utc && oi.Order.Status != "CANCELLED")
                        .GroupBy(oi => oi.ProductId)
                        .Select(g => new { ProductId = g.Key, Qty = g.Sum(x => x.Quantity) })
                        .ToListAsync()).ToDictionary(x => x.ProductId, x => x.Qty);

                    var lowStockProducts = await _context.Products.AsNoTracking()
                        .Where(p => p.StockQuantity <= p.MinStockLevel)
                        .OrderBy(p => p.StockQuantity)
                        .Take(12)
                        .Select(p => new { p.Id, p.Sku, p.Name, p.StockQuantity, p.MinStockLevel, p.CostPrice })
                        .ToListAsync();

                    decimal totalSupImport = vouchers.Sum(v => v.TotalAmount);
                    var summary = $"{suppliers.Count} nhà cung cấp | {vouchers.Count} phiếu nhập trong kỳ | Tổng giá trị nhập: {CopilotFallbackAnalyzer.FormatVnd(totalSupImport, vi)} | SP cần đặt bổ sung: {lowStockProducts.Count}";
                    var sb = new StringBuilder();
                    var bullets = new List<string>();

                    foreach (var s in suppliers.Take(20))
                    {
                        var sv = vouchers.Where(v => v.SupplierId == s.Id).ToList();
                        decimal amt = sv.Sum(x => x.TotalAmount);
                        decimal pctShare = totalSupImport > 0m ? Math.Round(amt * 100m / totalSupImport, 1) : 0m;
                        var items = sv.SelectMany(v => v.Items).ToList();
                        int fastCount = items.Select(i => i.ProductId).Distinct().Count(pid => sold30Map.GetValueOrDefault(pid, 0) > 0);
                        int distinctSkus = items.Select(i => i.ProductId).Distinct().Count();

                        var priceNotes = items
                            .Where(i => i.UnitPrice > 0)
                            .GroupBy(i => i.Product?.Name ?? $"SP#{i.ProductId}")
                            .Where(g => g.Select(x => x.UnitPrice).Distinct().Count() > 1)
                            .Select(g => $"{g.Key}: {g.Min(x => x.UnitPrice):N0}-{g.Max(x => x.UnitPrice):N0}đ")
                            .Take(2)
                            .ToList();

                        var line = $"{s.Name} ({s.Phone}) | {sv.Count} phiếu nhập | Giá trị: {amt.ToString("N0", vi)}đ ({pctShare}%) | {distinctSkus} SKU ({fastCount} mã bán chạy 30d)" +
                                   (priceNotes.Count > 0 ? $" | Biến động giá: {string.Join("; ", priceNotes)}" : "");
                        sb.AppendLine("- " + line);
                        if (bullets.Count < 5) bullets.Add(line);
                    }

                    if (lowStockProducts.Count > 0)
                    {
                        sb.AppendLine("Danh sách hàng đang dưới định mức cần cân nhắc đặt hàng:");
                        foreach (var lp in lowStockProducts)
                        {
                            var suggestQty = Math.Max(5, lp.MinStockLevel * 2 - lp.StockQuantity);
                            sb.AppendLine($"  * [{lp.Sku}] {lp.Name} | Tồn {lp.StockQuantity}/Min {lp.MinStockLevel} | Dự kiến đặt: {suggestQty} | Giá vốn tham chiếu: {lp.CostPrice.ToString("N0", vi)}đ");
                        }
                    }

                    var actions = new List<CopilotQuickActionDto>
                    {
                        new() { ActionType = "create_restock_draft", Label = "✨ Lập nháp Phiếu Nhập", PayloadJson = "{}" }
                    };
                    return (summary, sb.ToString(), bullets, actions);
                }

                case "categories":
                {
                    var cats = await _context.Categories.AsNoTracking().ToListAsync();
                    var prods = await _context.Products.AsNoTracking()
                        .Select(p => new { p.Id, p.Sku, p.Name, p.CategoryId, p.StockQuantity, p.CostPrice, p.Price })
                        .ToListAsync();
                    var prodCatMap = prods.ToDictionary(p => p.Id, p => p.CategoryId);

                    var since60Utc = nowUtc.AddDays(-60);
                    var soldItems = await _context.OrderItems.AsNoTracking()
                        .Where(oi => oi.Order != null && oi.Order.OrderDate >= since60Utc && oi.Order.Status != "CANCELLED")
                        .Select(oi => new { oi.ProductId, oi.Quantity, oi.Price })
                        .ToListAsync();

                    var catRevMap = new Dictionary<int, decimal>();
                    foreach (var si in soldItems)
                    {
                        if (prodCatMap.TryGetValue(si.ProductId, out var cid))
                        {
                            catRevMap[cid] = catRevMap.GetValueOrDefault(cid, 0m) + (si.Price * si.Quantity);
                        }
                    }

                    decimal totalCapital = prods.Sum(p => p.CostPrice * p.StockQuantity);
                    decimal total60dRev = catRevMap.Values.Sum();
                    var summary = $"{cats.Count} danh mục | {prods.Count} SKU | Tổng vốn tồn: {CopilotFallbackAnalyzer.FormatVnd(totalCapital, vi)} | Doanh thu 60d: {CopilotFallbackAnalyzer.FormatVnd(total60dRev, vi)}";
                    var sb = new StringBuilder();
                    var bullets = new List<string>();
                    foreach (var c in cats)
                    {
                        var cp = prods.Where(p => p.CategoryId == c.Id).ToList();
                        decimal cap = cp.Sum(x => x.CostPrice * x.StockQuantity);
                        decimal rev = catRevMap.GetValueOrDefault(c.Id, 0m);
                        decimal capPct = totalCapital > 0m ? Math.Round(cap * 100m / totalCapital, 1) : 0m;
                        decimal revPct = total60dRev > 0m ? Math.Round(rev * 100m / total60dRev, 1) : 0m;
                        var sampleNames = string.Join(", ", cp.Take(4).Select(x => $"[{x.Sku}] {x.Name}"));
                        var line = $"{c.Name} (#{c.Id}): {cp.Count} SP | Tồn {cp.Sum(x => x.StockQuantity)} | Vốn {cap.ToString("N0", vi)}đ ({capPct}%) | DT 60d {rev.ToString("N0", vi)}đ ({revPct}%)" +
                                   (string.IsNullOrEmpty(sampleNames) ? " | Danh mục rỗng" : $" | Mẫu: {sampleNames}");
                        sb.AppendLine("- " + line);
                        if (bullets.Count < 6) bullets.Add(line);
                    }
                    var actions = new List<CopilotQuickActionDto>
                    {
                        new() { ActionType = "navigate_products", Label = "Mở danh sách Sản phẩm", PayloadJson = JsonSerializer.Serialize(new { view = "products" }) },
                        new() { ActionType = "open_add_category", Label = "Thêm Danh mục mới", PayloadJson = JsonSerializer.Serialize(new { action = "add_category" }) }
                    };
                    return (summary, sb.ToString(), bullets, actions);
                }

                case "dashboard":
                {
                    var nowVn = nowUtc.AddHours(7);
                    var todayStartUtc = nowVn.Date.AddHours(-7);
                    var tomorrowStartUtc = todayStartUtc.AddDays(1);
                    var yesterdayStartUtc = todayStartUtc.AddDays(-1);
                    var sevenDaysAgoStartUtc = todayStartUtc.AddDays(-7);

                    var allRecentOrders = await _context.Orders.AsNoTracking()
                        .Where(o => o.Status != "CANCELLED" && o.OrderDate >= sevenDaysAgoStartUtc)
                        .Select(o => new { o.Id, o.OrderDate, o.TotalAmount, o.PaidAmount, o.Status })
                        .ToListAsync();

                    decimal todayRev = allRecentOrders
                        .Where(o => o.OrderDate >= todayStartUtc && o.OrderDate < tomorrowStartUtc)
                        .Sum(o => o.TotalAmount);
                    decimal yesterdayRev = allRecentOrders
                        .Where(o => o.OrderDate >= yesterdayStartUtc && o.OrderDate < todayStartUtc)
                        .Sum(o => o.TotalAmount);
                    decimal prev7dAvg = allRecentOrders
                        .Where(o => o.OrderDate < todayStartUtc)
                        .Sum(o => o.TotalAmount) / 7m;

                    var rangeOrdersQuery = _context.Orders.AsNoTracking().Where(o => o.Status != "CANCELLED");
                    if (fromUtc.HasValue) rangeOrdersQuery = rangeOrdersQuery.Where(o => o.OrderDate >= fromUtc.Value);
                    if (toUtc.HasValue) rangeOrdersQuery = rangeOrdersQuery.Where(o => o.OrderDate < toUtc.Value);
                    var rangeOrders = await rangeOrdersQuery
                        .Select(o => new { o.TotalAmount, o.PaidAmount, o.Status })
                        .ToListAsync();

                    decimal rangeRev = rangeOrders.Sum(o => o.TotalAmount);
                    decimal rangeDebt = rangeOrders.Sum(o => Math.Max(0m, o.TotalAmount - o.PaidAmount));
                    int pendingCount = await _context.Orders.AsNoTracking()
                        .CountAsync(o => o.Status == "PENDING");

                    var products = await _context.Products.AsNoTracking()
                        .Select(p => new { p.Sku, p.Name, p.StockQuantity, p.MinStockLevel, p.CostPrice, p.Price, p.ExpiryDate })
                        .ToListAsync();

                    decimal totalWarehouseCost = products.Sum(p => p.CostPrice * p.StockQuantity);
                    var top5LowStock = products
                        .Where(p => p.StockQuantity <= p.MinStockLevel)
                        .OrderBy(p => p.StockQuantity)
                        .Take(5)
                        .ToList();
                    var expCutoff = todayUtc.AddDays(14);
                    var top5Expiring = products
                        .Where(p => p.ExpiryDate.HasValue && p.ExpiryDate.Value.Date <= expCutoff)
                        .OrderBy(p => p.ExpiryDate)
                        .Take(5)
                        .ToList();

                    var summary =
                        $"DT hôm nay: {CopilotFallbackAnalyzer.FormatVnd(todayRev, vi)} (Hôm qua: {CopilotFallbackAnalyzer.FormatVnd(yesterdayRev, vi)} | TB 7d: {CopilotFallbackAnalyzer.FormatVnd(Math.Round(prev7dAvg, 0), vi)})" +
                        $" | Đơn PENDING: {pendingCount} | Vốn tồn kho: {CopilotFallbackAnalyzer.FormatVnd(totalWarehouseCost, vi)} | Tồn thấp: {top5LowStock.Count} | Cận hạn ≤14d: {top5Expiring.Count}";

                    var sb = new StringBuilder();
                    sb.AppendLine($"- Doanh thu theo bộ lọc ngày: {CopilotFallbackAnalyzer.FormatVnd(rangeRev, vi)} ({rangeOrders.Count} đơn) | Công nợ chưa thu: {CopilotFallbackAnalyzer.FormatVnd(rangeDebt, vi)}");
                    sb.AppendLine("- Top 5 mặt hàng chạm đáy tồn kho:");
                    foreach (var p in top5LowStock)
                    {
                        sb.AppendLine($"  * [{p.Sku}] {p.Name}: Tồn {p.StockQuantity} / Min {p.MinStockLevel}");
                    }
                    sb.AppendLine("- Top 5 mặt hàng cận hạn <= 14 ngày / quá hạn:");
                    foreach (var p in top5Expiring)
                    {
                        var daysLeft = (int)(p.ExpiryDate!.Value.Date - todayUtc).TotalDays;
                        sb.AppendLine($"  * [{p.Sku}] {p.Name}: Còn {daysLeft} ngày (Tồn {p.StockQuantity}, Vốn {(p.CostPrice * p.StockQuantity).ToString("N0", vi)}đ)");
                    }

                    var bullets = new List<string>
                    {
                        $"Doanh thu hôm nay: {CopilotFallbackAnalyzer.FormatVnd(todayRev, vi)} vs hôm qua {CopilotFallbackAnalyzer.FormatVnd(yesterdayRev, vi)} (TB 7 ngày: {CopilotFallbackAnalyzer.FormatVnd(Math.Round(prev7dAvg, 0), vi)}).",
                        $"Có {pendingCount} đơn hàng đang ở trạng thái PENDING cần duyệt/giao.",
                        $"Tổng vốn hàng đang nằm trong kho: {CopilotFallbackAnalyzer.FormatVnd(totalWarehouseCost, vi)}.",
                        $"Top cảnh báo tồn thấp ({top5LowStock.Count} mã): " + (top5LowStock.Count > 0 ? string.Join(", ", top5LowStock.Select(x => $"{x.Name} ({x.StockQuantity})")) : "Không có"),
                        $"Top cận hạn ≤14 ngày / quá hạn ({top5Expiring.Count} mã): " + (top5Expiring.Count > 0 ? string.Join(", ", top5Expiring.Select(x => x.Name)) : "Không có")
                    };

                    var actions = new List<CopilotQuickActionDto>
                    {
                        new() { ActionType = "navigate_expiring_products", Label = "Xem SP cận hạn", PayloadJson = JsonSerializer.Serialize(new { view = "products", shelf = "EXPIRING" }) },
                        new() { ActionType = "navigate_pending_orders", Label = "Xem đơn PENDING", PayloadJson = JsonSerializer.Serialize(new { view = "orders", status = "PENDING" }) },
                        new() { ActionType = "navigate_inventory", Label = "Mở Xuất - Nhập - Tồn", PayloadJson = JsonSerializer.Serialize(new { view = "inventory" }) }
                    };
                    return (summary, sb.ToString(), bullets, actions);
                }

                case "security_audit":
                {
                    var logQuery = _context.AuditLogs.AsNoTracking().AsQueryable();
                    if (fromUtc.HasValue) logQuery = logQuery.Where(l => l.CreatedAt >= fromUtc.Value);
                    if (toUtc.HasValue) logQuery = logQuery.Where(l => l.CreatedAt < toUtc.Value);

                    var logs = await logQuery.OrderByDescending(l => l.CreatedAt).Take(120).ToListAsync();
                    var users = await _context.Users.AsNoTracking()
                        .Select(u => new { u.Id, u.Name, u.Email, u.Role, u.CreatedAt })
                        .ToListAsync();
                    var adminCount = users.Count(u => string.Equals(u.Role, "Admin", StringComparison.OrdinalIgnoreCase));

                    var cancelledOrdersQuery = _context.Orders.AsNoTracking().Where(o => o.Status == "CANCELLED");
                    if (fromUtc.HasValue) cancelledOrdersQuery = cancelledOrdersQuery.Where(o => o.OrderDate >= fromUtc.Value);
                    if (toUtc.HasValue) cancelledOrdersQuery = cancelledOrdersQuery.Where(o => o.OrderDate < toUtc.Value);
                    var cancelledCount = await cancelledOrdersQuery.CountAsync();

                    var negAdjustQuery = _context.InventoryTransactions.AsNoTracking()
                        .Where(t => t.Type == "ADJUST" && t.Quantity < 0);
                    if (fromUtc.HasValue) negAdjustQuery = negAdjustQuery.Where(t => t.TransactionDate >= fromUtc.Value);
                    if (toUtc.HasValue) negAdjustQuery = negAdjustQuery.Where(t => t.TransactionDate < toUtc.Value);
                    var negAdjustCount = await negAdjustQuery.CountAsync();

                    var nightLogs = logs.Where(l =>
                    {
                        var vnHour = l.CreatedAt.AddHours(7).Hour;
                        return vnHour >= 22 || vnHour < 5;
                    }).ToList();

                    var deleteOrSensitiveLogs = logs.Where(l =>
                        l.Action.Contains("DELETE", StringComparison.OrdinalIgnoreCase) ||
                        l.Action.Contains("ROLE", StringComparison.OrdinalIgnoreCase) ||
                        l.Action.Contains("AI_CONFIG", StringComparison.OrdinalIgnoreCase) ||
                        l.Action.Contains("CANCEL", StringComparison.OrdinalIgnoreCase)).ToList();

                    var actorStats = logs.GroupBy(l => string.IsNullOrWhiteSpace(l.ActorEmail) ? "System" : l.ActorEmail)
                        .Select(g => new { Actor = g.Key, Total = g.Count(), Sensitive = g.Count(x => x.Action.Contains("DELETE", StringComparison.OrdinalIgnoreCase) || x.Action.Contains("CANCEL", StringComparison.OrdinalIgnoreCase)) })
                        .OrderByDescending(x => x.Total)
                        .Take(6)
                        .ToList();

                    var summary = $"{users.Count} tài khoản ({adminCount} Admin) | {logs.Count} nhật ký | Nhạy cảm: {deleteOrSensitiveLogs.Count} | Giờ đêm (22h-05h): {nightLogs.Count} | Đơn hủy: {cancelledCount} | Điều chỉnh âm: {negAdjustCount}";
                    var sb = new StringBuilder();
                    var bullets = new List<string>
                    {
                        $"Tổng số tài khoản: {users.Count} (trong đó có {adminCount} tài khoản Admin).",
                        $"Phát hiện {deleteOrSensitiveLogs.Count} thao tác nhạy cảm (xóa/đổi quyền/cấu hình AI/hủy đơn) và {nightLogs.Count} thao tác trong khung giờ 22:00-05:00.",
                        $"Giao dịch rủi ro trong kỳ: {cancelledCount} đơn hủy, {negAdjustCount} lần điều chỉnh giảm tồn kho."
                    };

                    sb.AppendLine("Danh sách tài khoản hệ thống:");
                    foreach (var u in users)
                    {
                        sb.AppendLine($"- [{u.Role}] {u.Name} ({u.Email}) | Tạo ngày {u.CreatedAt.AddHours(7):dd/MM/yyyy}");
                    }
                    sb.AppendLine("Thống kê hoạt động theo nhân sự:");
                    foreach (var a in actorStats)
                    {
                        var line = $"{a.Actor}: {a.Total} thao tác (nhạy cảm: {a.Sensitive})";
                        sb.AppendLine("- " + line);
                        if (bullets.Count < 5) bullets.Add(line);
                    }
                    sb.AppendLine("Chi tiết nhật ký gần nhất:");
                    foreach (var l in logs.Take(20))
                    {
                        sb.AppendLine($"- [{l.CreatedAt.AddHours(7):dd/MM HH:mm}] {l.ActorEmail} -> {l.Action} ({l.EntityType}): {l.Details}");
                    }
                    return (summary, sb.ToString(), bullets, new List<CopilotQuickActionDto>());
                }

                case "reports":
                default:
                {
                    var periodEnd = toUtc ?? nowUtc.Date.AddDays(1);
                    var periodStart = fromUtc ?? periodEnd.AddDays(-30);
                    var spanDays = Math.Max(1, (int)(periodEnd - periodStart).TotalDays);
                    var prevStart = periodStart.AddDays(-spanDays);
                    var prevEnd = periodStart;

                    var curOrders = await _context.Orders.AsNoTracking()
                        .Where(o => o.OrderDate >= periodStart && o.OrderDate < periodEnd)
                        .Select(o => new { o.Id, o.Status, o.TotalAmount, o.PaidAmount })
                        .ToListAsync();
                    var prevOrders = await _context.Orders.AsNoTracking()
                        .Where(o => o.OrderDate >= prevStart && o.OrderDate < prevEnd && o.Status != "CANCELLED")
                        .Select(o => new { o.TotalAmount })
                        .ToListAsync();

                    var activeCur = curOrders.Where(o => o.Status != "CANCELLED").ToList();
                    var curCancelled = curOrders.Count - activeCur.Count;
                    decimal curRev = activeCur.Sum(o => o.TotalAmount);
                    decimal prevRev = prevOrders.Sum(o => o.TotalAmount);
                    decimal revChangePct = prevRev > 0m ? Math.Round((curRev - prevRev) * 100m / prevRev, 1) : 0m;
                    decimal curDebt = activeCur.Sum(o => Math.Max(0m, o.TotalAmount - o.PaidAmount));
                    decimal curAov = activeCur.Count > 0 ? Math.Round(curRev / activeCur.Count, 0) : 0m;

                    var curOrderIds = activeCur.Select(o => o.Id).ToHashSet();
                    var soldItems = await _context.OrderItems.AsNoTracking()
                        .Where(oi => curOrderIds.Contains(oi.OrderId))
                        .Select(oi => new { oi.ProductId, oi.Quantity, oi.Price })
                        .ToListAsync();

                    var products = await _context.Products.AsNoTracking()
                        .Select(p => new { p.Id, p.Sku, p.Name, p.StockQuantity, p.MinStockLevel, p.CostPrice, p.Price })
                        .ToListAsync();
                    var prodMap = products.ToDictionary(p => p.Id);

                    var top10RevProducts = soldItems
                        .GroupBy(i => i.ProductId)
                        .Select(g => new
                        {
                            ProductId = g.Key,
                            Qty = g.Sum(x => x.Quantity),
                            Rev = g.Sum(x => x.Quantity * x.Price)
                        })
                        .OrderByDescending(x => x.Rev)
                        .Take(10)
                        .ToList();

                    var soldProdIds = soldItems.Select(i => i.ProductId).ToHashSet();
                    var unsoldProducts = products
                        .Where(p => p.StockQuantity > 0 && !soldProdIds.Contains(p.Id))
                        .OrderByDescending(p => p.CostPrice * p.StockQuantity)
                        .Take(8)
                        .ToList();

                    var vouchersInPeriod = await _context.InventoryVouchers.AsNoTracking()
                        .Where(v => v.VoucherDate >= periodStart && v.VoucherDate < periodEnd)
                        .Select(v => new { v.Type, v.TotalAmount })
                        .ToListAsync();
                    decimal periodImportVal = vouchersInPeriod.Where(v => v.Type == "IN").Sum(v => v.TotalAmount);
                    decimal periodExportVal = vouchersInPeriod.Where(v => v.Type == "OUT").Sum(v => v.TotalAmount);
                    decimal stockCapital = products.Sum(p => p.CostPrice * p.StockQuantity);

                    var summary =
                        $"DT kỳ này ({spanDays}d): {CopilotFallbackAnalyzer.FormatVnd(curRev, vi)} (Kỳ trước: {CopilotFallbackAnalyzer.FormatVnd(prevRev, vi)}, {(revChangePct >= 0 ? "+" : "")}{revChangePct}%)" +
                        $" | Đơn thành công: {activeCur.Count} (Hủy: {curCancelled}) | AOV: {CopilotFallbackAnalyzer.FormatVnd(curAov, vi)} | Nhập kho: {CopilotFallbackAnalyzer.FormatVnd(periodImportVal, vi)} | Vốn tồn: {CopilotFallbackAnalyzer.FormatVnd(stockCapital, vi)}";

                    var sb = new StringBuilder();
                    var bullets = new List<string>
                    {
                        $"Doanh thu kỳ {periodStart.AddHours(7):dd/MM}-{periodEnd.AddDays(-1).AddHours(7):dd/MM}: {CopilotFallbackAnalyzer.FormatVnd(curRev, vi)} so với kỳ trước {CopilotFallbackAnalyzer.FormatVnd(prevRev, vi)} ({(revChangePct >= 0 ? "+" : "")}{revChangePct}%).",
                        $"Số đơn hiệu lực: {activeCur.Count} | Đơn hủy: {curCancelled} | Giá trị đơn TB (AOV): {CopilotFallbackAnalyzer.FormatVnd(curAov, vi)} | Công nợ chưa thu: {CopilotFallbackAnalyzer.FormatVnd(curDebt, vi)}.",
                        $"Dòng hàng trong kỳ: Tổng nhập kho {CopilotFallbackAnalyzer.FormatVnd(periodImportVal, vi)} | Xuất kho trực tiếp {CopilotFallbackAnalyzer.FormatVnd(periodExportVal, vi)}.",
                        $"Tổng vốn tồn kho hiện tại: {CopilotFallbackAnalyzer.FormatVnd(stockCapital, vi)} ({unsoldProducts.Count} mã tồn >0 nhưng chưa bán được trong kỳ)."
                    };

                    sb.AppendLine("Top 10 sản phẩm đóng góp doanh thu lớn nhất trong kỳ:");
                    foreach (var tp in top10RevProducts)
                    {
                        var pName = prodMap.TryGetValue(tp.ProductId, out var pr) ? $"[{pr.Sku}] {pr.Name}" : $"SP#{tp.ProductId}";
                        sb.AppendLine($"- {pName} | SL bán: {tp.Qty} | Doanh thu: {tp.Rev.ToString("N0", vi)}đ");
                    }
                    if (unsoldProducts.Count > 0)
                    {
                        sb.AppendLine("Sản phẩm tồn kho nhưng không có đơn bán trong kỳ:");
                        foreach (var up in unsoldProducts)
                        {
                            sb.AppendLine($"- [{up.Sku}] {up.Name} | Tồn: {up.StockQuantity} | Vốn chôn: {(up.CostPrice * up.StockQuantity).ToString("N0", vi)}đ");
                        }
                    }

                    return (summary, sb.ToString(), bullets, new List<CopilotQuickActionDto>());
                }
            }
        }

        public async Task<ServiceResult<ProductAutoFillResponseDto>> AutoFillProductAsync(ProductAutoFillRequestDto request)
        {
            var name = (request?.ProductName ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                return ServiceResult<ProductAutoFillResponseDto>.Fail(400, "Vui lòng nhập Tên sản phẩm để AI gợi ý.");
            }

            var categories = await _context.Categories.AsNoTracking()
                .Select(c => new { c.Id, c.Name })
                .ToListAsync();
            var existingProducts = await _context.Products.AsNoTracking()
                .Select(p => new { p.Sku, p.Name, p.CategoryId, p.Price, p.CostPrice, p.ExpiryDate })
                .ToListAsync();

            var existingSkus = new HashSet<string>(
                existingProducts.Select(p => (p.Sku ?? string.Empty).Trim().ToUpperInvariant()),
                StringComparer.OrdinalIgnoreCase);

            var fallback = BuildRuleBasedAutoFill(
                name,
                request?.CurrentCategoryName,
                request?.ImportPrice,
                categories.Select(c => (c.Id, c.Name)).ToList(),
                existingProducts.Select(p => (p.Sku, p.Name, p.CategoryId, p.Price)).ToList(),
                existingSkus);

            var catJson = string.Join(", ", categories.Select(c => $"{c.Id}:{c.Name}"));
            var sampleRef = string.Join("; ", existingProducts.Take(12).Select(p => $"[{p.Sku}] {p.Name}={p.Price:N0}đ"));

            var sysPrompt =
                "Bạn là hệ thống chuẩn hóa dữ liệu kho hàng KhoXR. " +
                "Hãy trả về DUY NHẤT 1 JSON object hợp lệ (không giải thích thêm, không bọc markdown) với đúng các khóa: " +
                "suggestedSku (chữ hoa không dấu nối gạch ngang, duy nhất), suggestedCategoryId (int khớp danh sách danh mục), " +
                "suggestedUnit (Cái/Hộp/Chai/Lon/Túi/Kg/Bộ), suggestedPrice (số VNĐ hợp lý, bội số 1000), " +
                "suggestedShelfLifeDays (số nguyên ngày hạn dùng nếu là thực phẩm/đồ uống/mỹ phẩm, ngược lại null), " +
                "suggestedDescription (mô tả bán hàng tiếng Việt 1-2 câu súc tích).";

            var userPrompt =
                $"Tên sản phẩm mới: {name}\n" +
                $"Danh mục gợi ý hiện tại: {request?.CurrentCategoryName ?? "Chưa chọn"}\n" +
                $"Giá nhập (nếu có): {(request?.ImportPrice.HasValue == true && request.ImportPrice.Value > 0 ? request.ImportPrice.Value.ToString("N0") + "đ" : "Chưa nhập")}\n" +
                $"Danh mục sẵn có trong SQL Server (Id:Name): {catJson}\n" +
                $"Mẫu sản phẩm & SKU hiện có: {sampleRef}\n" +
                $"Danh sách SKU đã tồn tại cần tránh trùng: {string.Join(",", existingSkus.Take(40))}";

            var llmResult = await _llmGateway.GenerateAsync(sysPrompt, userPrompt, maxOutputTokens: 500);
            if (llmResult.Success && TryParseAutoFillJson(llmResult.Content, out var parsed))
            {
                var matchedCat = categories.FirstOrDefault(c => c.Id == parsed.SuggestedCategoryId)
                    ?? categories.FirstOrDefault(c => c.Id == fallback.SuggestedCategoryId)
                    ?? categories.FirstOrDefault();

                var uniqueSku = EnsureUniqueSku(
                    string.IsNullOrWhiteSpace(parsed.SuggestedSku) ? fallback.SuggestedSku : parsed.SuggestedSku,
                    existingSkus);

                var price = parsed.SuggestedPrice > 0m
                    ? Math.Round(parsed.SuggestedPrice, 2)
                    : fallback.SuggestedPrice;

                return ServiceResult<ProductAutoFillResponseDto>.Ok(new ProductAutoFillResponseDto
                {
                    SuggestedSku = uniqueSku,
                    SuggestedCategoryId = matchedCat?.Id ?? fallback.SuggestedCategoryId,
                    SuggestedCategoryName = matchedCat?.Name ?? fallback.SuggestedCategoryName,
                    SuggestedUnit = string.IsNullOrWhiteSpace(parsed.SuggestedUnit) ? fallback.SuggestedUnit : parsed.SuggestedUnit.Trim(),
                    SuggestedPrice = price,
                    SuggestedShelfLifeDays = parsed.SuggestedShelfLifeDays ?? fallback.SuggestedShelfLifeDays,
                    SuggestedDescription = string.IsNullOrWhiteSpace(parsed.SuggestedDescription) ? fallback.SuggestedDescription : parsed.SuggestedDescription.Trim(),
                    UsedLiveAi = true,
                    ModelUsed = llmResult.ModelUsed
                });
            }

            return ServiceResult<ProductAutoFillResponseDto>.Ok(fallback);
        }

        private static string GetTaskInstruction(string module, string taskType)
        {
            if (module == "dashboard")
            {
                return taskType switch
                {
                    "daily_briefing" => "TÁC VỤ: Bản tin điều hành đầu ngày — chỉ đích danh 3 việc khẩn cấp nhất chủ kho cần làm ngay hôm nay kèm con số cụ thể từ SQL Server.",
                    "anomaly_alert" => "TÁC VỤ: Phát hiện điểm nghẽn & rủi ro — chỉ ra sụt giảm doanh thu (nếu có), đơn treo PENDING, nguy cơ đứt hàng chủ lực hoặc hủy hàng cận hạn.",
                    "growth_strategy" => "TÁC VỤ: Đề xuất chiến lược đẩy doanh số trong tuần dựa trên cơ cấu tồn kho và công nợ hiện tại.",
                    _ => "TÁC VỤ: Trả lời câu hỏi điều hành tự chọn dựa trên số liệu thực tế."
                };
            }
            if (module == "categories")
            {
                return taskType switch
                {
                    "portfolio_balance" => "TÁC VỤ: Tối ưu cơ cấu vốn theo ngành hàng — chỉ rõ danh mục nào chôn vốn lớn nhưng doanh thu 60 ngày thấp cần thu hẹp, và danh mục quay vòng nhanh cần mở rộng.",
                    "misplaced_audit" => "TÁC VỤ: Rà soát danh mục rỗng, trùng lặp hoặc sản phẩm có dấu hiệu gắn nhầm nhóm hàng.",
                    "pricing_tier" => "TÁC VỤ: Đề xuất chiến lược định giá và biên lợi nhuận mục tiêu cho từng ngành hàng.",
                    _ => "TÁC VỤ: Phân tích tổng hợp hiệu quả danh mục."
                };
            }
            if (module == "inventory")
            {
                return taskType switch
                {
                    "restock_forecast" => "TÁC VỤ: Dự báo đứt hàng & Đề xuất số lượng cần nhập cho 14-30 ngày tới dựa trên tốc độ bán/ngày và Days of Supply.",
                    "cycle_count_plan" => "TÁC VỤ: Gợi ý danh sách ưu tiên kiểm kê kho hôm nay (các mã biến động mạnh, giá trị cao hoặc từng điều chỉnh lệch tồn).",
                    "fefo_dispatch_check" => "TÁC VỤ: Cảnh báo thứ tự xuất kho FEFO & hàng cận hạn cần đẩy gấp.",
                    "voucher_anomaly" => "TÁC VỤ: Rà soát lịch sử phiếu nhập/xuất bất thường trong kỳ chọn lọc.",
                    _ => "TÁC VỤ: Phân tích vận hành Xuất - Nhập - Tồn."
                };
            }
            if (module == "orders")
            {
                return taskType switch
                {
                    "fulfillment_priority" => "TÁC VỤ: Xếp thứ tự ưu tiên đóng gói & giao hàng (ưu tiên đơn giá trị lớn, đơn chờ lâu hoặc đơn chứa hàng thực phẩm cần giao sớm).",
                    "cancellation_insight" => "TÁC VỤ: Phân tích nguyên nhân đơn hủy / đơn treo và đề xuất cách khắc phục.",
                    "customer_message" => "TÁC VỤ: Soạn mẫu tin nhắn CSKH chuẩn lịch sự (xác nhận đơn, thông báo đang giao, xin lỗi trễ hoặc nhắc thanh toán khéo léo) gắn đúng mã đơn và tên khách.",
                    "promotion_bundle" => "TÁC VỤ: Đề xuất chương trình mua kèm tăng giá trị trung bình đơn (AOV).",
                    _ => "TÁC VỤ: Phân tích quản trị đơn hàng."
                };
            }
            if (module == "customers")
            {
                return taskType switch
                {
                    "rfm_segmentation" => "TÁC VỤ: Phân nhóm Khách hàng theo RFM (Khách VIP chủ lực, Khách mua đều, Khách ngủ đông >30 ngày, Khách mới 1 đơn) kèm đề xuất hành động từng nhóm.",
                    "winback_campaign" => "TÁC VỤ: Xây dựng chiến dịch kéo khách ngủ đông quay lại (kèm mẫu tin nhắn Zalo/SMS cá nhân hóa dựa trên món khách từng hay mua).",
                    "vip_care" => "TÁC VỤ: Đề xuất chính sách chăm sóc, tích điểm & chiết khấu giữ chân Top khách VIP.",
                    "single_customer_pitch" => "TÁC VỤ: Phân tích sâu lịch sử mua hàng riêng của vị khách được chọn và soạn tin nhắn gợi ý đúng mặt hàng sẵn kho nên chào bán hôm nay.",
                    _ => "TÁC VỤ: Phân tích chăm sóc khách hàng CRM."
                };
            }
            if (module == "suppliers")
            {
                return taskType switch
                {
                    "supplier_scorecard" => "TÁC VỤ: Chấm điểm hiệu quả & rủi ro từng Nhà cung cấp (tỷ trọng bán chạy vs tồn đọng, biến động đơn giá nhập).",
                    "price_negotiation" => "TÁC VỤ: Đưa ra luận điểm đàm phán chiết khấu / giãn công nợ dựa trên sản lượng đã nhập thực tế.",
                    "draft_purchase_order" => "TÁC VỤ: Tự động soạn Thư / Tin nhắn Đặt hàng (Purchase Order) chuyên nghiệp gửi Nhà cung cấp cho các mặt hàng đang thiếu tồn kho, có bảng Tên hàng | ĐVT | Số lượng dự kiến để copy gửi Zalo/Email ngay.",
                    "diversify_risk" => "TÁC VỤ: Cảnh báo rủi ro phụ thuộc nguồn cung (>50% giá trị nhập từ 1 NCC) & gợi ý phân bổ đơn nhập.",
                    _ => "TÁC VỤ: Đánh giá và tối ưu thu mua Nhà cung cấp."
                };
            }
            if (module == "reports")
            {
                return taskType switch
                {
                    "chart_narrative" => "TÁC VỤ: Đọc hiểu biểu đồ & Giải thích biến động doanh thu — chỉ rõ vì sao kỳ này tăng/giảm so với kỳ liền trước, mặt hàng nào kéo doanh thu lên hoặc xuống.",
                    "revenue_forecast" => "TÁC VỤ: Dự báo doanh thu & dòng tiền 7-30 ngày tới dựa trên xu hướng thực tế và tốc độ bán.",
                    "profit_optimization" => "TÁC VỤ: Đề xuất cắt giảm chi phí chôn vốn (hàng ế không bán được trong kỳ) & tối ưu biên lợi nhuận.",
                    "executive_report" => "TÁC VỤ: Soạn Báo cáo Quản trị Tổng hợp chuẩn văn phong điều hành dành cho Giám đốc (Tình hình kinh doanh, Tài chính công nợ, Rủi ro tồn kho, Kế hoạch kỳ tới).",
                    _ => "TÁC VỤ: Phân tích báo cáo tài chính kho."
                };
            }
            if (module == "security_audit")
            {
                return taskType switch
                {
                    "anomaly_scan" => "TÁC VỤ: Quét hành vi bất thường & Chống thất thoát nội bộ (xóa/sửa liên tục, hủy đơn bất thường, điều chỉnh âm tồn kho, thao tác trong khung giờ 22:00-05:00).",
                    "rbac_review" => "TÁC VỤ: Rà soát phân quyền tài khoản Users (cảnh báo số lượng Admin, nguyên tắc tối thiểu quyền).",
                    "audit_summary" => "TÁC VỤ: Tóm tắt nhật ký hoạt động hệ thống theo từng nhân sự trong kỳ.",
                    _ => "TÁC VỤ: Giám sát an ninh hệ thống KhoXR."
                };
            }
            return string.Empty;
        }

        public async Task<ServiceResult<RestockDraftSuggestionResponseDto>> SuggestRestockDraftAsync(RestockDraftRequestDto? request)
        {
            var targetDays = Math.Clamp(request?.TargetDays ?? 14, 7, 60);
            var maxItems = Math.Clamp(request?.MaxItems ?? 10, 1, 25);
            var nowUtc = DateTime.UtcNow;
            var since30Utc = nowUtc.AddDays(-30);

            var products = await _context.Products.AsNoTracking()
                .Select(p => new { p.Id, p.Sku, p.Name, p.StockQuantity, p.MinStockLevel, p.CostPrice, p.Price })
                .ToListAsync();

            var soldRows = await _context.OrderItems.AsNoTracking()
                .Where(oi => oi.Order != null && oi.Order.OrderDate >= since30Utc && oi.Order.Status != "CANCELLED")
                .GroupBy(oi => oi.ProductId)
                .Select(g => new { ProductId = g.Key, Qty = g.Sum(x => x.Quantity) })
                .ToListAsync();
            var soldMap = soldRows.ToDictionary(x => x.ProductId, x => x.Qty);

            var recentInTx = await _context.InventoryTransactions.AsNoTracking()
                .Include(t => t.Voucher)
                .Where(t => t.Type == "IN" && t.UnitPrice > 0)
                .OrderByDescending(t => t.TransactionDate)
                .Select(t => new { t.ProductId, t.UnitPrice, SupplierId = t.Voucher != null ? t.Voucher.SupplierId : t.SupplierId })
                .ToListAsync();

            var latestInMap = recentInTx
                .GroupBy(x => x.ProductId)
                .ToDictionary(g => g.Key, g => g.First());

            var draftItems = new List<RestockDraftItemDto>();
            foreach (var p in products)
            {
                var sold30 = soldMap.GetValueOrDefault(p.Id, 0);
                var avgDaily = Math.Round(sold30 / 30m, 2);
                var targetStock = Math.Max(p.MinStockLevel * 2, (int)Math.Ceiling(avgDaily * targetDays));
                var daysLeft = avgDaily > 0m ? p.StockQuantity / avgDaily : 999m;

                if (p.StockQuantity <= p.MinStockLevel || (avgDaily > 0m && daysLeft < targetDays))
                {
                    var suggestedQty = Math.Max(5, targetStock - p.StockQuantity);
                    var latestIn = latestInMap.GetValueOrDefault(p.Id);
                    var unitPrice = latestIn != null && latestIn.UnitPrice > 0m
                        ? latestIn.UnitPrice
                        : (p.CostPrice > 0m ? p.CostPrice : Math.Round(p.Price * 0.78m, 0));

                    var reason = p.StockQuantity <= p.MinStockLevel
                        ? $"Tồn ({p.StockQuantity}) <= định mức ({p.MinStockLevel})"
                        : $"Đủ bán ~{Math.Round(daysLeft, 1)} ngày (bán {avgDaily}/ngày)";

                    draftItems.Add(new RestockDraftItemDto
                    {
                        ProductId = p.Id,
                        Sku = p.Sku,
                        ProductName = p.Name,
                        CurrentStock = p.StockQuantity,
                        AvgDailySales = avgDaily,
                        SuggestedQuantity = suggestedQty,
                        SuggestedUnitPrice = unitPrice,
                        PreferredSupplierId = latestIn?.SupplierId,
                        Reason = reason
                    });
                }
            }

            var ordered = draftItems
                .OrderBy(i => i.CurrentStock <= 0 ? 0 : 1)
                .ThenByDescending(i => i.AvgDailySales)
                .ThenBy(i => i.CurrentStock)
                .Take(maxItems)
                .ToList();

            var advice = ordered.Count == 0
                ? "Tất cả mặt hàng hiện đang ở mức tồn kho an toàn, chưa phát sinh nhu cầu nhập gấp."
                : $"Đề xuất nhập bổ sung {ordered.Count} mặt hàng cho chu kỳ {targetDays} ngày tới (ưu tiên các mã chạm ngưỡng hoặc tốc độ tiêu thụ cao).";

            var llmResult = ordered.Count > 0
                ? await _llmGateway.GenerateAsync(
                    "Bạn là cố vấn thu mua KhoXR. Hãy viết đúng 2 câu ngắn bằng tiếng Việt tóm tắt ưu tiên nhập kho dựa trên danh sách sản phẩm dưới đây.",
                    string.Join("\n", ordered.Select(x => $"- {x.Sku} {x.ProductName}: Tồn {x.CurrentStock}, Gợi ý nhập {x.SuggestedQuantity}, Lý do: {x.Reason}")),
                    maxOutputTokens: 200)
                : new LlmGatewayResult { Success = false };

            return ServiceResult<RestockDraftSuggestionResponseDto>.Ok(new RestockDraftSuggestionResponseDto
            {
                Advice = llmResult.Success ? llmResult.Content : advice,
                UsedLiveAi = llmResult.Success,
                ModelUsed = llmResult.Success ? llmResult.ModelUsed : "SQL-Restock-Engine",
                Items = ordered
            });
        }

        public async Task<ServiceResult<OrderUpsellResponseDto>> SuggestOrderUpsellAsync(OrderUpsellRequestDto request)
        {
            var cartIds = request?.CartProductIds?.Where(id => id > 0).Distinct().ToHashSet() ?? new HashSet<int>();
            var todayUtc = DateTime.UtcNow.Date;

            var eligibleProducts = await _context.Products.AsNoTracking()
                .Where(p => p.StockQuantity > 0
                    && !cartIds.Contains(p.Id)
                    && (p.ExpiryDate == null || p.ExpiryDate >= todayUtc))
                .Select(p => new { p.Id, p.Sku, p.Name, p.Price, p.StockQuantity, p.CategoryId, p.ExpiryDate })
                .ToListAsync();

            var eligibleMap = eligibleProducts.ToDictionary(p => p.Id);
            var scores = new Dictionary<int, (int Score, string Reason)>();

            // 1. Co-occurrence in historical OrderItems
            if (cartIds.Count > 0)
            {
                var relatedOrderIds = await _context.OrderItems.AsNoTracking()
                    .Where(oi => cartIds.Contains(oi.ProductId))
                    .Select(oi => oi.OrderId)
                    .Distinct()
                    .Take(100)
                    .ToListAsync();

                if (relatedOrderIds.Count > 0)
                {
                    var coBought = await _context.OrderItems.AsNoTracking()
                        .Where(oi => relatedOrderIds.Contains(oi.OrderId) && !cartIds.Contains(oi.ProductId))
                        .GroupBy(oi => oi.ProductId)
                        .Select(g => new { ProductId = g.Key, Count = g.Count() })
                        .OrderByDescending(x => x.Count)
                        .Take(10)
                        .ToListAsync();

                    foreach (var cb in coBought)
                    {
                        if (eligibleMap.ContainsKey(cb.ProductId))
                        {
                            scores[cb.ProductId] = (cb.Count * 10, "Khách thường mua kèm sản phẩm này");
                        }
                    }
                }
            }

            // 2. Customer purchase history
            if (request?.CustomerId.HasValue == true && request.CustomerId.Value > 0)
            {
                var custFavs = await _context.OrderItems.AsNoTracking()
                    .Where(oi => oi.Order != null && oi.Order.CustomerId == request.CustomerId.Value && oi.Order.Status != "CANCELLED" && !cartIds.Contains(oi.ProductId))
                    .GroupBy(oi => oi.ProductId)
                    .Select(g => new { ProductId = g.Key, Qty = g.Sum(x => x.Quantity) })
                    .OrderByDescending(x => x.Qty)
                    .Take(5)
                    .ToListAsync();

                foreach (var cf in custFavs)
                {
                    if (eligibleMap.ContainsKey(cf.ProductId))
                    {
                        var curScore = scores.TryGetValue(cf.ProductId, out var existing) ? existing.Score : 0;
                        scores[cf.ProductId] = (curScore + 8 + cf.Qty, "Sản phẩm khách quen hay đặt mua");
                    }
                }
            }

            // 3. Fill remaining up to 4 items with high-stock / near-expiry non-expired products
            foreach (var p in eligibleProducts.OrderByDescending(x => x.StockQuantity))
            {
                if (!scores.ContainsKey(p.Id))
                {
                    var reason = p.ExpiryDate.HasValue && p.ExpiryDate.Value.Date <= todayUtc.AddDays(30)
                        ? "Ưu đãi tốt, hàng mới sẵn kho giao ngay"
                        : "Bán chạy sẵn kho, dễ chốt kèm đơn";
                    scores[p.Id] = (1, reason);
                }
            }

            var topPick = scores
                .OrderByDescending(kv => kv.Value.Score)
                .Take(4)
                .Select(kv =>
                {
                    var p = eligibleMap[kv.Key];
                    return new OrderUpsellItemDto
                    {
                        ProductId = p.Id,
                        ProductName = p.Name,
                        Sku = p.Sku,
                        Price = p.Price,
                        AvailableStock = p.StockQuantity,
                        ShortPitch = kv.Value.Reason
                    };
                })
                .ToList();

            return ServiceResult<OrderUpsellResponseDto>.Ok(new OrderUpsellResponseDto
            {
                UsedLiveAi = false,
                ModelUsed = "SQL-Basket-Affinity",
                Suggestions = topPick
            });
        }

        private static ProductAutoFillResponseDto BuildRuleBasedAutoFill(
            string name,
            string? currentCategoryName,
            decimal? importPrice,
            List<(int Id, string Name)> categories,
            List<(string Sku, string Name, int CategoryId, decimal Price)> existingProducts,
            HashSet<string> existingSkus)
        {
            var lower = RemoveDiacritics(name).ToLowerInvariant();
            var matchedCat = categories.FirstOrDefault(c =>
                !string.IsNullOrWhiteSpace(currentCategoryName) &&
                RemoveDiacritics(c.Name).Contains(RemoveDiacritics(currentCategoryName), StringComparison.OrdinalIgnoreCase));

            if (matchedCat.Id == 0)
            {
                if (ContainsAny(lower, "tra", "ca phe", "sua", "nuoc", "banh", "keo", "mi", "gao", "thuc pham", "do uong"))
                {
                    matchedCat = categories.FirstOrDefault(c =>
                    {
                        var cn = RemoveDiacritics(c.Name).ToLowerInvariant();
                        return cn.Contains("thuc pham") || cn.Contains("do uong") || cn.Contains("tieu dung");
                    });
                }
                else if (ContainsAny(lower, "laptop", "dien thoai", "iphone", "chuot", "ban phim", "tai nghe", "sac", "man hinh", "cap"))
                {
                    matchedCat = categories.FirstOrDefault(c =>
                    {
                        var cn = RemoveDiacritics(c.Name).ToLowerInvariant();
                        return cn.Contains("dien tu") || cn.Contains("cong nghe") || cn.Contains("phu kien");
                    });
                }
                else if (ContainsAny(lower, "may khoan", "kim", "bua", "den", "noi", "bep", "gia dung"))
                {
                    matchedCat = categories.FirstOrDefault(c =>
                    {
                        var cn = RemoveDiacritics(c.Name).ToLowerInvariant();
                        return cn.Contains("gia dung") || cn.Contains("thiet bi") || cn.Contains("co khi");
                    });
                }
            }

            if (matchedCat.Id == 0 && categories.Count > 0)
            {
                matchedCat = categories.First();
            }

            var unit = "Cái";
            if (ContainsAny(lower, "chai", "ml", "lit", "nuoc", "tra")) unit = "Chai";
            else if (ContainsAny(lower, "lon")) unit = "Lon";
            else if (ContainsAny(lower, "hop", "sua", "banh")) unit = "Hộp";
            else if (ContainsAny(lower, "tui", "bich", "goi")) unit = "Túi";
            else if (ContainsAny(lower, "kg", "gam")) unit = "Kg";
            else if (ContainsAny(lower, "bo", "combo")) unit = "Bộ";

            int? shelfDays = null;
            if (ContainsAny(lower, "tra", "sua", "nuoc", "ca phe", "banh", "keo", "thuc pham", "gao", "mi", "my pham", "kem"))
            {
                shelfDays = ContainsAny(lower, "sua tuoi", "banh tuoi") ? 30 : 180;
            }

            decimal price;
            if (importPrice.HasValue && importPrice.Value > 0m)
            {
                price = Math.Ceiling((importPrice.Value * 1.28m) / 1000m) * 1000m;
            }
            else
            {
                var sameCatPrices = existingProducts
                    .Where(p => p.CategoryId == matchedCat.Id && p.Price > 0m)
                    .Select(p => p.Price)
                    .OrderBy(p => p)
                    .ToList();
                if (sameCatPrices.Count > 0)
                {
                    price = Math.Round(sameCatPrices[sameCatPrices.Count / 2] / 1000m) * 1000m;
                }
                else
                {
                    price = shelfDays.HasValue ? 25000m : 199000m;
                }
            }

            var prefix = BuildCategoryPrefix(matchedCat.Name);
            var slugTokens = RemoveDiacritics(name)
                .ToUpperInvariant()
                .Split(new[] { ' ', '-', '_', '/', ',', '.' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(t => new string(t.Where(char.IsLetterOrDigit).ToArray()))
                .Where(t => t.Length > 0)
                .Take(3);
            var baseSku = $"{prefix}-{string.Join("-", slugTokens)}";
            var uniqueSku = EnsureUniqueSku(baseSku, existingSkus);

            var desc = shelfDays.HasValue
                ? $"{name} chính hãng, đóng gói quy cách {unit}, bảo quản nơi khô ráo thoáng mát."
                : $"{name} chất lượng cao, quy cách {unit}, sẵn sàng xuất kho giao nhanh toàn quốc.";

            return new ProductAutoFillResponseDto
            {
                SuggestedSku = uniqueSku,
                SuggestedCategoryId = matchedCat.Id,
                SuggestedCategoryName = string.IsNullOrEmpty(matchedCat.Name) ? "Danh mục chung" : matchedCat.Name,
                SuggestedUnit = unit,
                SuggestedPrice = price,
                SuggestedShelfLifeDays = shelfDays,
                SuggestedDescription = desc,
                UsedLiveAi = false,
                ModelUsed = "SQL-Rule-AutoFill"
            };
        }

        private static bool TryParseAutoFillJson(string raw, out ProductAutoFillResponseDto parsed)
        {
            parsed = new ProductAutoFillResponseDto();
            try
            {
                var cleaned = raw.Trim();
                if (cleaned.StartsWith("```"))
                {
                    var firstNewline = cleaned.IndexOf('\n');
                    if (firstNewline >= 0) cleaned = cleaned[(firstNewline + 1)..];
                    var lastFence = cleaned.LastIndexOf("```", StringComparison.Ordinal);
                    if (lastFence >= 0) cleaned = cleaned[..lastFence];
                    cleaned = cleaned.Trim();
                }

                var result = JsonSerializer.Deserialize<ProductAutoFillResponseDto>(cleaned, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
                if (result == null) return false;
                parsed = result;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string EnsureUniqueSku(string rawSku, HashSet<string> existingSkus)
        {
            var clean = RemoveDiacritics(rawSku)
                .ToUpperInvariant()
                .Replace(" ", "-");
            var sb = new StringBuilder();
            foreach (var ch in clean)
            {
                if (char.IsLetterOrDigit(ch) || ch == '-') sb.Append(ch);
            }
            var baseCode = sb.ToString().Trim('-');
            if (string.IsNullOrWhiteSpace(baseCode)) baseCode = "SP-NEW";
            if (baseCode.Length > 28) baseCode = baseCode[..28].Trim('-');

            if (!existingSkus.Contains(baseCode)) return baseCode;

            for (var i = 2; i <= 999; i++)
            {
                var candidate = $"{baseCode}-{i:D2}";
                if (!existingSkus.Contains(candidate)) return candidate;
            }
            return $"{baseCode}-{DateTime.UtcNow:HHmmss}";
        }

        private static string BuildCategoryPrefix(string? catName)
        {
            var clean = RemoveDiacritics(catName ?? string.Empty).ToLowerInvariant();
            if (clean.Contains("thuc pham") || clean.Contains("do uong")) return "FOOD";
            if (clean.Contains("dien tu") || clean.Contains("cong nghe")) return "TECH";
            if (clean.Contains("gia dung")) return "HOME";
            if (clean.Contains("thoi trang")) return "FASH";
            return "KHO";
        }

        private static bool ContainsAny(string text, params string[] keywords)
            => keywords.Any(k => text.Contains(k, StringComparison.Ordinal));

        private static string RemoveDiacritics(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            var normalized = text.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(normalized.Length);
            foreach (var ch in normalized)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }
    }
}
