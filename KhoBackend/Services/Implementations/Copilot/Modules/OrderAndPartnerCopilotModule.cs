using System.Globalization;
using System.Text;
using System.Text.Json;
using KhoBackend.Data;
using KhoBackend.DTOs.Chat;
using KhoBackend.Helpers;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations.Copilot.Modules
{
    internal static class OrderAndPartnerCopilotModule
    {
        public static async Task<CopilotContextResult> BuildOrdersAsync(
            AppDbContext context,
            List<int> ids,
            DateTime? fromUtc,
            DateTime? toUtc,
            bool anonymizePii,
            CultureInfo vi)
        {
            var query = context.Orders.AsNoTracking()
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
                var phoneDisplay = anonymizePii ? PiiMasker.MaskPhone(o.Customer?.Phone) : (o.Customer?.Phone ?? "--");
                var line = $"Đơn #{o.Id} ({o.Status}) | Ngày {o.OrderDate.AddHours(7):dd/MM} | KH: {o.Customer?.Name ?? "Khách lẻ"} ({phoneDisplay}) | Tổng: {o.TotalAmount.ToString("N0", vi)}đ | Nợ: {oDebt.ToString("N0", vi)}đ" +
                           (hasPerishable ? " | Có hàng HSD" : "");
                sb.AppendLine("- " + line);
                if (bullets.Count < 5) bullets.Add(line);
            }
            var actions = new List<CopilotQuickActionDto>
            {
                new() { ActionType = "filter_pending_orders", Label = "Xem đơn PENDING", PayloadJson = JsonSerializer.Serialize(new { status = "PENDING" }) },
                new() { ActionType = "filter_debt_orders", Label = "Xem đơn còn nợ", PayloadJson = JsonSerializer.Serialize(new { hasDebt = true }) }
            };
            return new CopilotContextResult(summary, sb.ToString(), bullets, actions);
        }

        public static async Task<CopilotContextResult> BuildCustomersAsync(
            AppDbContext context,
            List<int> ids,
            string taskType,
            DateTime nowUtc,
            DateTime todayUtc,
            DateTime? fromUtc,
            DateTime? toUtc,
            bool anonymizePii,
            CultureInfo vi)
        {
            var custQuery = context.Customers.AsNoTracking().AsQueryable();
            if (ids.Count > 0) custQuery = custQuery.Where(c => ids.Contains(c.Id));
            var customers = await custQuery.ToListAsync();
            var custIds = customers.Select(c => c.Id).ToHashSet();

            var orderQuery = context.Orders.AsNoTracking()
                .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Product)
                .Where(o => o.Status != "CANCELLED" && custIds.Contains(o.CustomerId));
            if (fromUtc.HasValue) orderQuery = orderQuery.Where(o => o.OrderDate >= fromUtc.Value);
            if (toUtc.HasValue) orderQuery = orderQuery.Where(o => o.OrderDate < toUtc.Value);

            var validOrders = await orderQuery.ToListAsync();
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
                return new { Customer = c, cOrders.Count, spend, debt, aov, daysInactive, segment, topProds };
            })
            .OrderByDescending(x => x.spend)
            .ToList();

            var summary = $"{customers.Count} KH (VIP: {vipCount} | Mua đều: {activeCount} | Ngủ đông >30d: {dormantCount} | Mới: {newCount}) | Doanh số: {CopilotFallbackAnalyzer.FormatVnd(totalSpendAll, vi)} | Công nợ: {CopilotFallbackAnalyzer.FormatVnd(totalDebtAll, vi)}";

            foreach (var cs in custStats.Take(20))
            {
                var recencyStr = cs.daysInactive.HasValue ? $"{cs.daysInactive.Value} ngày chưa mua lại" : "Chưa có đơn trong kỳ";
                var phoneDisplay = anonymizePii ? PiiMasker.MaskPhone(cs.Customer.Phone) : cs.Customer.Phone;
                var emailPart = string.IsNullOrWhiteSpace(cs.Customer.Email)
                    ? string.Empty
                    : $" | {(anonymizePii ? PiiMasker.MaskEmail(cs.Customer.Email) : cs.Customer.Email)}";
                var line = $"[{cs.segment}] {cs.Customer.Name} ({phoneDisplay}{emailPart}) | {cs.Count} đơn | Chi tiêu: {cs.spend.ToString("N0", vi)}đ | AOV: {cs.aov.ToString("N0", vi)}đ | Nợ: {cs.debt.ToString("N0", vi)}đ | {recencyStr}" +
                           (cs.topProds.Count > 0 ? $" | Hay mua: {string.Join(", ", cs.topProds)}" : "");
                sb.AppendLine("- " + line);
                if (bullets.Count < 5) bullets.Add(line);
            }

            if (customers.Count == 1 || taskType == "single_customer_pitch")
            {
                var pitchProds = await context.Products.AsNoTracking()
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

            return new CopilotContextResult(summary, sb.ToString(), bullets, new List<CopilotQuickActionDto>());
        }

        public static async Task<CopilotContextResult> BuildSuppliersAsync(
            AppDbContext context,
            List<int> ids,
            DateTime nowUtc,
            DateTime? fromUtc,
            DateTime? toUtc,
            bool isPrivilegedFinancial,
            bool anonymizePii,
            CultureInfo vi)
        {
            var supQuery = context.Suppliers.AsNoTracking().AsQueryable();
            if (ids.Count > 0) supQuery = supQuery.Where(s => ids.Contains(s.Id));
            var suppliers = await supQuery.ToListAsync();
            var supIds = suppliers.Select(s => s.Id).ToHashSet();

            var voucherQuery = context.InventoryVouchers.AsNoTracking()
                .Where(v => v.Type == "IN" && v.SupplierId != null && supIds.Contains(v.SupplierId.Value));
            if (fromUtc.HasValue) voucherQuery = voucherQuery.Where(v => v.VoucherDate >= fromUtc.Value);
            if (toUtc.HasValue) voucherQuery = voucherQuery.Where(v => v.VoucherDate < toUtc.Value);

            var vouchers = await voucherQuery
                .Include(v => v.Items)
                .ThenInclude(i => i.Product)
                .ToListAsync();

            var since30Utc = nowUtc.AddDays(-30);
            var sold30Map = (await context.OrderItems.AsNoTracking()
                .Where(oi => oi.Order != null && oi.Order.OrderDate >= since30Utc && oi.Order.Status != "CANCELLED")
                .GroupBy(oi => oi.ProductId)
                .Select(g => new { ProductId = g.Key, Qty = g.Sum(x => x.Quantity) })
                .ToListAsync()).ToDictionary(x => x.ProductId, x => x.Qty);

            var lowStockProducts = await context.Products.AsNoTracking()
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

                var supPhone = anonymizePii ? PiiMasker.MaskPhone(s.Phone) : s.Phone;
                var line = $"{s.Name} ({supPhone}) | {sv.Count} phiếu nhập | Giá trị: {amt.ToString("N0", vi)}đ ({pctShare}%) | {distinctSkus} SKU ({fastCount} mã bán chạy 30d)" +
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
                    var costPart = isPrivilegedFinancial ? $" | Giá vốn tham chiếu: {lp.CostPrice.ToString("N0", vi)}đ" : string.Empty;
                    sb.AppendLine($"  * [{lp.Sku}] {lp.Name} | Tồn {lp.StockQuantity}/Min {lp.MinStockLevel} | Dự kiến đặt: {suggestQty}{costPart}");
                }
            }

            var actions = new List<CopilotQuickActionDto>
            {
                new() { ActionType = "create_restock_draft", Label = "✨ Lập nháp Phiếu Nhập", PayloadJson = "{}" }
            };
            return new CopilotContextResult(summary, sb.ToString(), bullets, actions);
        }
    }
}
