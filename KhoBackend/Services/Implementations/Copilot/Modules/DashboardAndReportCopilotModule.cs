using System.Globalization;
using System.Text;
using System.Text.Json;
using KhoBackend.Data;
using KhoBackend.DTOs.Chat;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations.Copilot.Modules
{
    internal static class DashboardAndReportCopilotModule
    {
        public static async Task<CopilotContextResult> BuildDashboardAsync(
            AppDbContext context,
            DateTime nowUtc,
            DateTime todayUtc,
            DateTime? fromUtc,
            DateTime? toUtc,
            bool isPrivilegedFinancial,
            CultureInfo vi)
        {
            var nowVn = nowUtc.AddHours(7);
            var todayStartUtc = nowVn.Date.AddHours(-7);
            var tomorrowStartUtc = todayStartUtc.AddDays(1);
            var yesterdayStartUtc = todayStartUtc.AddDays(-1);
            var sevenDaysAgoStartUtc = todayStartUtc.AddDays(-7);

            var allRecentOrders = await context.Orders.AsNoTracking()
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

            var rangeOrdersQuery = context.Orders.AsNoTracking().Where(o => o.Status != "CANCELLED");
            if (fromUtc.HasValue) rangeOrdersQuery = rangeOrdersQuery.Where(o => o.OrderDate >= fromUtc.Value);
            if (toUtc.HasValue) rangeOrdersQuery = rangeOrdersQuery.Where(o => o.OrderDate < toUtc.Value);
            var rangeOrders = await rangeOrdersQuery
                .Select(o => new { o.TotalAmount, o.PaidAmount, o.Status })
                .ToListAsync();

            decimal rangeRev = rangeOrders.Sum(o => o.TotalAmount);
            decimal rangeDebt = rangeOrders.Sum(o => Math.Max(0m, o.TotalAmount - o.PaidAmount));
            int pendingCount = await context.Orders.AsNoTracking()
                .CountAsync(o => o.Status == "PENDING");

            var products = await context.Products.AsNoTracking()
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

            var summary = isPrivilegedFinancial
                ? $"DT hôm nay: {CopilotFallbackAnalyzer.FormatVnd(todayRev, vi)} (Hôm qua: {CopilotFallbackAnalyzer.FormatVnd(yesterdayRev, vi)} | TB 7d: {CopilotFallbackAnalyzer.FormatVnd(Math.Round(prev7dAvg, 0), vi)})" +
                  $" | Đơn PENDING: {pendingCount} | Vốn tồn kho: {CopilotFallbackAnalyzer.FormatVnd(totalWarehouseCost, vi)} | Tồn thấp: {top5LowStock.Count} | Cận hạn ≤14d: {top5Expiring.Count}"
                : $"DT hôm nay: {CopilotFallbackAnalyzer.FormatVnd(todayRev, vi)} (Hôm qua: {CopilotFallbackAnalyzer.FormatVnd(yesterdayRev, vi)} | TB 7d: {CopilotFallbackAnalyzer.FormatVnd(Math.Round(prev7dAvg, 0), vi)})" +
                  $" | Đơn PENDING: {pendingCount} | Tồn thấp: {top5LowStock.Count} | Cận hạn ≤14d: {top5Expiring.Count}";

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
                var costDetail = isPrivilegedFinancial ? $", Vốn {(p.CostPrice * p.StockQuantity).ToString("N0", vi)}đ" : string.Empty;
                sb.AppendLine($"  * [{p.Sku}] {p.Name}: Còn {daysLeft} ngày (Tồn {p.StockQuantity}{costDetail})");
            }

            var bullets = new List<string>
            {
                $"Doanh thu hôm nay: {CopilotFallbackAnalyzer.FormatVnd(todayRev, vi)} vs hôm qua {CopilotFallbackAnalyzer.FormatVnd(yesterdayRev, vi)} (TB 7 ngày: {CopilotFallbackAnalyzer.FormatVnd(Math.Round(prev7dAvg, 0), vi)}).",
                $"Có {pendingCount} đơn hàng đang ở trạng thái PENDING cần duyệt/giao."
            };
            if (isPrivilegedFinancial)
            {
                bullets.Add($"Tổng vốn hàng đang nằm trong kho: {CopilotFallbackAnalyzer.FormatVnd(totalWarehouseCost, vi)}.");
            }
            bullets.Add($"Top cảnh báo tồn thấp ({top5LowStock.Count} mã): " + (top5LowStock.Count > 0 ? string.Join(", ", top5LowStock.Select(x => $"{x.Name} ({x.StockQuantity})")) : "Không có"));
            bullets.Add($"Top cận hạn ≤14 ngày / quá hạn ({top5Expiring.Count} mã): " + (top5Expiring.Count > 0 ? string.Join(", ", top5Expiring.Select(x => x.Name)) : "Không có"));

            var actions = new List<CopilotQuickActionDto>
            {
                new() { ActionType = "navigate_expiring_products", Label = "Xem SP cận hạn", PayloadJson = JsonSerializer.Serialize(new { view = "products", shelf = "EXPIRING" }) },
                new() { ActionType = "navigate_pending_orders", Label = "Xem đơn PENDING", PayloadJson = JsonSerializer.Serialize(new { view = "orders", status = "PENDING" }) },
                new() { ActionType = "navigate_inventory", Label = "Mở Xuất - Nhập - Tồn", PayloadJson = JsonSerializer.Serialize(new { view = "inventory" }) }
            };
            return new CopilotContextResult(summary, sb.ToString(), bullets, actions);
        }

        public static async Task<CopilotContextResult> BuildReportsAsync(
            AppDbContext context,
            DateTime nowUtc,
            DateTime? fromUtc,
            DateTime? toUtc,
            CultureInfo vi)
        {
            var periodEnd = toUtc ?? nowUtc.Date.AddDays(1);
            var periodStart = fromUtc ?? periodEnd.AddDays(-30);
            var spanDays = Math.Max(1, (int)(periodEnd - periodStart).TotalDays);
            var prevStart = periodStart.AddDays(-spanDays);
            var prevEnd = periodStart;

            var curOrders = await context.Orders.AsNoTracking()
                .Where(o => o.OrderDate >= periodStart && o.OrderDate < periodEnd)
                .Select(o => new { o.Id, o.Status, o.TotalAmount, o.PaidAmount })
                .ToListAsync();
            var prevOrders = await context.Orders.AsNoTracking()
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
            var soldItems = await context.OrderItems.AsNoTracking()
                .Where(oi => curOrderIds.Contains(oi.OrderId))
                .Select(oi => new { oi.ProductId, oi.Quantity, oi.Price })
                .ToListAsync();

            var products = await context.Products.AsNoTracking()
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

            var vouchersInPeriod = await context.InventoryVouchers.AsNoTracking()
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

            return new CopilotContextResult(summary, sb.ToString(), bullets, new List<CopilotQuickActionDto>());
        }
    }
}
