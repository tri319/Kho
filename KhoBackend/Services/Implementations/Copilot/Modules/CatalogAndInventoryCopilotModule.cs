using System.Globalization;
using System.Text;
using System.Text.Json;
using KhoBackend.Data;
using KhoBackend.DTOs.Chat;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations.Copilot.Modules
{
    internal static class CatalogAndInventoryCopilotModule
    {
        public static async Task<CopilotContextResult> BuildProductsAsync(
            AppDbContext context,
            List<int> ids,
            DateTime todayUtc,
            bool isPrivilegedFinancial,
            CultureInfo vi)
        {
            var query = context.Products.AsNoTracking().AsQueryable();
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

            var summary = isPrivilegedFinancial
                ? $"{items.Count} SP | Tổng tồn: {totalUnits:N0} | Vốn tồn: {CopilotFallbackAnalyzer.FormatVnd(totalCost, vi)} | Bán lẻ: {CopilotFallbackAnalyzer.FormatVnd(totalRetail, vi)} | Tồn thấp: {lowCount} | Cận/hết hạn: {expCount}"
                : $"{items.Count} SP | Tổng tồn: {totalUnits:N0} | Bán lẻ: {CopilotFallbackAnalyzer.FormatVnd(totalRetail, vi)} | Tồn thấp: {lowCount} | Cận/hết hạn: {expCount}";
            var top = isPrivilegedFinancial
                ? items.OrderByDescending(x => x.CostPrice * x.StockQuantity).Take(25).ToList()
                : items.OrderByDescending(x => x.Price * x.StockQuantity).Take(25).ToList();

            var sb = new StringBuilder();
            var bullets = new List<string>();
            foreach (var p in top)
            {
                var line = isPrivilegedFinancial
                    ? $"[{p.Sku}] {p.Name} | Tồn: {p.StockQuantity} (Min {p.MinStockLevel}) | Vốn: {p.CostPrice.ToString("N0", vi)}đ | Bán: {p.Price.ToString("N0", vi)}đ"
                    : $"[{p.Sku}] {p.Name} | Tồn: {p.StockQuantity} (Min {p.MinStockLevel}) | Bán: {p.Price.ToString("N0", vi)}đ";
                sb.AppendLine("- " + line);
                if (bullets.Count < 5) bullets.Add(line);
            }
            var actions = new List<CopilotQuickActionDto>
            {
                new() { ActionType = "filter_low_stock", Label = "Lọc hàng tồn thấp", PayloadJson = JsonSerializer.Serialize(new { stockStatus = "low_stock" }) },
                new() { ActionType = "sort_fefo", Label = "Sắp xếp FEFO", PayloadJson = JsonSerializer.Serialize(new { sortBy = "fefo_asc" }) }
            };
            return new CopilotContextResult(summary, sb.ToString(), bullets, actions);
        }

        public static async Task<CopilotContextResult> BuildCategoriesAsync(
            AppDbContext context,
            DateTime nowUtc,
            bool isPrivilegedFinancial,
            CultureInfo vi)
        {
            var cats = await context.Categories.AsNoTracking().ToListAsync();
            var prods = await context.Products.AsNoTracking()
                .Select(p => new { p.Id, p.Sku, p.Name, p.CategoryId, p.StockQuantity, p.CostPrice, p.Price })
                .ToListAsync();
            var prodCatMap = prods.ToDictionary(p => p.Id, p => p.CategoryId);

            var since60Utc = nowUtc.AddDays(-60);
            var soldItems = await context.OrderItems.AsNoTracking()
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
            var summary = isPrivilegedFinancial
                ? $"{cats.Count} danh mục | {prods.Count} SKU | Tổng vốn tồn: {CopilotFallbackAnalyzer.FormatVnd(totalCapital, vi)} | Doanh thu 60d: {CopilotFallbackAnalyzer.FormatVnd(total60dRev, vi)}"
                : $"{cats.Count} danh mục | {prods.Count} SKU | Doanh thu 60d: {CopilotFallbackAnalyzer.FormatVnd(total60dRev, vi)}";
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
                var capitalPart = isPrivilegedFinancial ? $" | Vốn {cap.ToString("N0", vi)}đ ({capPct}%)" : string.Empty;
                var line = $"{c.Name} (#{c.Id}): {cp.Count} SP | Tồn {cp.Sum(x => x.StockQuantity)}{capitalPart} | DT 60d {rev.ToString("N0", vi)}đ ({revPct}%)" +
                           (string.IsNullOrEmpty(sampleNames) ? " | Danh mục rỗng" : $" | Mẫu: {sampleNames}");
                sb.AppendLine("- " + line);
                if (bullets.Count < 6) bullets.Add(line);
            }
            var actions = new List<CopilotQuickActionDto>
            {
                new() { ActionType = "navigate_products", Label = "Mở danh sách Sản phẩm", PayloadJson = JsonSerializer.Serialize(new { view = "products" }) },
                new() { ActionType = "open_add_category", Label = "Thêm Danh mục mới", PayloadJson = JsonSerializer.Serialize(new { action = "add_category" }) }
            };
            return new CopilotContextResult(summary, sb.ToString(), bullets, actions);
        }

        public static async Task<CopilotContextResult> BuildInventoryAsync(
            AppDbContext context,
            List<int> ids,
            DateTime nowUtc,
            DateTime todayUtc,
            DateTime? fromUtc,
            DateTime? toUtc,
            bool isPrivilegedFinancial,
            CultureInfo vi)
        {
            var since30Utc = nowUtc.AddDays(-30);
            var sold30Rows = await context.OrderItems.AsNoTracking()
                .Where(oi => oi.Order != null && oi.Order.OrderDate >= since30Utc && oi.Order.Status != "CANCELLED")
                .GroupBy(oi => oi.ProductId)
                .Select(g => new { ProductId = g.Key, Qty = g.Sum(x => x.Quantity) })
                .ToListAsync();
            var outTx30Rows = await context.InventoryTransactions.AsNoTracking()
                .Where(t => t.Type == "OUT" && t.TransactionDate >= since30Utc)
                .GroupBy(t => t.ProductId)
                .Select(g => new { ProductId = g.Key, Qty = g.Sum(x => Math.Abs(x.Quantity)) })
                .ToListAsync();

            var soldMap = sold30Rows.ToDictionary(x => x.ProductId, x => x.Qty);
            var outTxMap = outTx30Rows.ToDictionary(x => x.ProductId, x => x.Qty);

            var allProducts = await context.Products.AsNoTracking()
                .Select(p => new { p.Id, p.Sku, p.Name, p.StockQuantity, p.MinStockLevel, p.CostPrice, p.Price, p.ExpiryDate })
                .ToListAsync();

            var query = context.InventoryVouchers.AsNoTracking().AsQueryable();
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

            var summary = isPrivilegedFinancial
                ? $"{vouchers.Count} phiếu kho | Nhập: {CopilotFallbackAnalyzer.FormatVnd(totalIn, vi)} | Xuất: {CopilotFallbackAnalyzer.FormatVnd(totalOut, vi)} | Điều chỉnh: {adjustCount} | Cần nhập gấp: {urgentRestock} SP | Cận hạn: {expiringCount} SP"
                : $"{vouchers.Count} phiếu kho | Điều chỉnh: {adjustCount} | Cần nhập gấp: {urgentRestock} SP | Cận hạn: {expiringCount} SP";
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
                var amountPart = isPrivilegedFinancial ? $" | {v.TotalAmount.ToString("N0", vi)}đ" : string.Empty;
                var vLine = $"Phiếu {v.VoucherNumber} ({v.Type}) | {v.VoucherDate.AddHours(7):dd/MM} | Đối tác: {v.PartnerName ?? "--"} | SL: {v.TotalQuantity}{amountPart}";
                sb.AppendLine("- " + vLine);
            }
            var actions = new List<CopilotQuickActionDto>
            {
                new() { ActionType = "create_restock_draft", Label = "✨ Lập nháp Phiếu Nhập từ AI", PayloadJson = "{}" },
                new() { ActionType = "filter_vouchers_in", Label = "Lọc phiếu Nhập", PayloadJson = JsonSerializer.Serialize(new { type = "IN" }) },
                new() { ActionType = "filter_vouchers_out", Label = "Lọc phiếu Xuất", PayloadJson = JsonSerializer.Serialize(new { type = "OUT" }) }
            };
            return new CopilotContextResult(summary, sb.ToString(), bullets, actions);
        }
    }
}
