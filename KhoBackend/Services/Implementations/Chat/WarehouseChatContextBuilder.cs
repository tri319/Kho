using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using KhoBackend.Data;
using KhoBackend.DTOs.Chat;
using KhoBackend.Helpers;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations.Chat
{
    internal static class WarehouseChatContextBuilder
    {
        private static readonly SemaphoreSlim _snapshotLock = new(1, 1);
        private static readonly ConcurrentDictionary<(string DbKey, bool IncludeFinancial, bool AnonymizePii), (DateTime ExpiresUtc, string Text, ChatStatsDto Stats)> _snapshotCache = new();

        public static async Task<(string ContextText, ChatStatsDto Stats)> GetCachedWarehouseContextAsync(
            AppDbContext context,
            bool includeFinancialSensitive,
            bool anonymizePii)
        {
            var dbKey = context.Database.GetDbConnection().Database ?? string.Empty;
            var cacheKey = (dbKey, includeFinancialSensitive, anonymizePii);
            if (_snapshotCache.TryGetValue(cacheKey, out var cached) &&
                DateTime.UtcNow < cached.ExpiresUtc &&
                !string.IsNullOrEmpty(cached.Text))
            {
                return (cached.Text, cached.Stats);
            }

            await _snapshotLock.WaitAsync();
            try
            {
                if (_snapshotCache.TryGetValue(cacheKey, out cached) &&
                    DateTime.UtcNow < cached.ExpiresUtc &&
                    !string.IsNullOrEmpty(cached.Text))
                {
                    return (cached.Text, cached.Stats);
                }

                var (text, stats) = await BuildWarehouseContextAsync(context, includeFinancialSensitive, anonymizePii);
                _snapshotCache[cacheKey] = (DateTime.UtcNow.AddSeconds(20), text, stats);
                return (text, stats);
            }
            finally
            {
                _snapshotLock.Release();
            }
        }

        private static async Task<(string ContextText, ChatStatsDto Stats)> BuildWarehouseContextAsync(
            AppDbContext context,
            bool includeFinancialSensitive,
            bool anonymizePii)
        {
            var vi = CultureInfo.GetCultureInfo("vi-VN");
            var nowUtc = DateTime.UtcNow;
            var nowVn = nowUtc.AddHours(7);
            var expiringCutoffExclusive = nowUtc.Date.AddDays(31);

            var categoriesCount = await context.Categories.AsNoTracking().CountAsync();
            var categories = await context.Categories.AsNoTracking()
                .OrderBy(c => c.Id)
                .Select(c => new { c.Id, c.Name })
                .Take(50)
                .ToListAsync();
            var catMap = categories.ToDictionary(c => c.Id, c => c.Name);

            var catProductCounts = await context.Products.AsNoTracking()
                .GroupBy(p => p.CategoryId)
                .Select(g => new { CategoryId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.CategoryId, x => x.Count);

            var productAgg = await context.Products.AsNoTracking()
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    TotalProducts = g.Count(),
                    TotalStockQty = g.Sum(p => p.StockQuantity),
                    TotalInvRetail = g.Sum(p => p.Price * p.StockQuantity),
                    TotalInvCost = g.Sum(p => p.CostPrice * p.StockQuantity),
                    LowStockCount = g.Count(p => p.StockQuantity <= p.MinStockLevel),
                    ExpiringCount = g.Count(p => p.ExpiryDate != null && p.ExpiryDate < expiringCutoffExclusive)
                })
                .FirstOrDefaultAsync();

            var lowStockList = await context.Products.AsNoTracking()
                .Where(p => p.StockQuantity <= p.MinStockLevel)
                .OrderBy(p => p.StockQuantity)
                .ThenBy(p => p.Id)
                .Select(p => new { p.Sku, p.Name, p.StockQuantity, p.MinStockLevel, p.Price })
                .Take(15)
                .ToListAsync();

            var expiringList = await context.Products.AsNoTracking()
                .Where(p => p.ExpiryDate != null && p.ExpiryDate < expiringCutoffExclusive)
                .OrderBy(p => p.ExpiryDate)
                .ThenBy(p => p.Id)
                .Select(p => new { p.Sku, p.Name, p.ExpiryDate, p.StockQuantity })
                .Take(15)
                .ToListAsync();

            var sampleProducts = await context.Products.AsNoTracking()
                .OrderBy(p => p.StockQuantity)
                .ThenBy(p => p.Id)
                .Select(p => new { p.Sku, p.Name, p.CategoryId, p.Price, p.StockQuantity, p.MinStockLevel, p.ExpiryDate })
                .Take(35)
                .ToListAsync();

            var customersCount = await context.Customers.AsNoTracking().CountAsync();
            var topCustomers = await context.Customers.AsNoTracking()
                .OrderByDescending(c => c.TotalPurchased)
                .ThenBy(c => c.Id)
                .Select(c => new { c.Id, c.Name, c.Phone, c.TotalPurchased })
                .Take(8)
                .ToListAsync();

            var topCustIds = topCustomers.Select(c => c.Id).ToList();
            var topCustDebtMap = topCustIds.Count > 0
                ? await context.Orders.AsNoTracking()
                    .Where(o => topCustIds.Contains(o.CustomerId) && o.Status != "CANCELLED" && o.TotalAmount > o.PaidAmount)
                    .GroupBy(o => o.CustomerId)
                    .Select(g => new { CustomerId = g.Key, Debt = g.Sum(o => o.TotalAmount - o.PaidAmount) })
                    .ToDictionaryAsync(x => x.CustomerId, x => x.Debt)
                : new Dictionary<int, decimal>();
            var topCustReturnMap = topCustIds.Count > 0
                ? await context.OrderReturns.AsNoTracking()
                    .Where(r => r.Order != null && topCustIds.Contains(r.Order.CustomerId) && r.Order.Status != "CANCELLED")
                    .GroupBy(r => r.Order!.CustomerId)
                    .Select(g => new { CustomerId = g.Key, Returned = g.Sum(r => r.TotalRefundAmount) })
                    .ToDictionaryAsync(x => x.CustomerId, x => x.Returned)
                : new Dictionary<int, decimal>();

            var suppliersCount = await context.Suppliers.AsNoTracking().CountAsync();
            var suppliers = await context.Suppliers.AsNoTracking()
                .OrderBy(s => s.Id)
                .Select(s => new { s.Id, s.Name, s.Phone })
                .Take(10)
                .ToListAsync();

            var orderAgg = await context.Orders.AsNoTracking()
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    TotalOrders = g.Count(),
                    CompletedOrders = g.Count(o => o.Status == "COMPLETED"),
                    PendingOrders = g.Count(o => o.Status == "PENDING"),
                    ShippedOrders = g.Count(o => o.Status == "SHIPPED"),
                    CancelledOrders = g.Count(o => o.Status == "CANCELLED"),
                    TotalRevenueRaw = g.Sum(o => o.Status != "CANCELLED" ? o.TotalAmount : 0m),
                    TotalDebtRaw = g.Sum(o => o.Status != "CANCELLED" && o.TotalAmount > o.PaidAmount ? o.TotalAmount - o.PaidAmount : 0m)
                })
                .FirstOrDefaultAsync();

            var totalReturnedActive = await context.OrderReturns.AsNoTracking()
                .Where(r => r.Order != null && r.Order.Status != "CANCELLED")
                .SumAsync(r => (decimal?)r.TotalRefundAmount) ?? 0m;

            var recentOrders = await context.Orders.AsNoTracking()
                .OrderByDescending(o => o.OrderDate)
                .ThenByDescending(o => o.Id)
                .Select(o => new { o.Id, o.CustomerId, o.OrderDate, o.Status, o.TotalAmount, o.PaidAmount })
                .Take(10)
                .ToListAsync();

            var recentOrderIds = recentOrders.Select(o => o.Id).ToList();
            var recentCustIds = recentOrders.Select(o => o.CustomerId).Distinct().ToList();

            var recentCustMap = recentCustIds.Count > 0
                ? await context.Customers.AsNoTracking()
                    .Where(c => recentCustIds.Contains(c.Id))
                    .Select(c => new { c.Id, c.Name })
                    .ToDictionaryAsync(c => c.Id, c => c.Name)
                : new Dictionary<int, string>();

            var recentOrderItems = recentOrderIds.Count > 0
                ? await context.OrderItems.AsNoTracking()
                    .Where(oi => recentOrderIds.Contains(oi.OrderId))
                    .Select(oi => new { oi.OrderId, oi.ProductId, oi.Quantity })
                    .ToListAsync()
                : [];

            var recentProdIds = recentOrderItems.Select(oi => oi.ProductId).Distinct().ToList();
            var recentProdNameMap = recentProdIds.Count > 0
                ? await context.Products.AsNoTracking()
                    .Where(p => recentProdIds.Contains(p.Id))
                    .Select(p => new { p.Id, p.Name })
                    .ToDictionaryAsync(p => p.Id, p => p.Name)
                : new Dictionary<int, string>();

            var vouchers = await context.InventoryVouchers.AsNoTracking()
                .OrderByDescending(v => v.VoucherDate)
                .ThenByDescending(v => v.Id)
                .Select(v => new
                {
                    v.VoucherNumber,
                    v.Type,
                    v.VoucherDate,
                    v.PartnerName,
                    v.TotalQuantity,
                    v.TotalAmount
                })
                .Take(8)
                .ToListAsync();

            var usersCount = await context.Users.AsNoTracking().CountAsync();
            var usersList = includeFinancialSensitive
                ? await context.Users.AsNoTracking()
                    .OrderBy(u => u.Id)
                    .Select(u => new { u.Name, u.Email, u.Role })
                    .Take(15)
                    .ToListAsync()
                : [];

            var totalProducts = productAgg?.TotalProducts ?? 0;
            var totalStockQty = productAgg?.TotalStockQty ?? 0;
            var totalInvRetail = productAgg?.TotalInvRetail ?? 0m;
            var totalInvCost = includeFinancialSensitive ? (productAgg?.TotalInvCost ?? 0m) : 0m;
            var lowStockCount = productAgg?.LowStockCount ?? 0;
            var expiringCount = productAgg?.ExpiringCount ?? 0;

            var totalOrders = orderAgg?.TotalOrders ?? 0;
            var completedOrders = orderAgg?.CompletedOrders ?? 0;
            var pendingOrders = orderAgg?.PendingOrders ?? 0;
            var shippedOrders = orderAgg?.ShippedOrders ?? 0;
            var cancelledOrders = orderAgg?.CancelledOrders ?? 0;

            var totalRevenue = Math.Max(0m, (orderAgg?.TotalRevenueRaw ?? 0m) - totalReturnedActive);
            var totalDebt = Math.Max(0m, (orderAgg?.TotalDebtRaw ?? 0m) - totalReturnedActive);

            decimal totalCogs = 0m;
            if (includeFinancialSensitive)
            {
                totalCogs = await context.OrderItems.AsNoTracking()
                    .Where(oi => oi.Order != null && oi.Order.Status != "CANCELLED")
                    .SumAsync(oi => (decimal?)((oi.CostPrice > 0m
                        ? oi.CostPrice
                        : (oi.Product != null && oi.Product.CostPrice > 0m ? oi.Product.CostPrice : oi.Price * 0.78m)) * oi.Quantity)) ?? 0m;
            }
            decimal grossProfit = totalRevenue - totalCogs;
            var recentItemsByOrder = recentOrderItems
                .GroupBy(oi => oi.OrderId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var sb = new StringBuilder();
            sb.AppendLine("[1. TỔNG QUAN HỆ THỐNG]");
            sb.AppendLine($"- Tổng mặt hàng: {totalProducts} | Tổng tồn kho: {totalStockQty}");
            sb.AppendLine(includeFinancialSensitive
                ? $"- Giá trị kho (giá bán): {totalInvRetail.ToString("N0", vi)} đ | Vốn kho: {totalInvCost.ToString("N0", vi)} đ"
                : $"- Giá trị kho (giá bán): {totalInvRetail.ToString("N0", vi)} đ");
            sb.AppendLine($"- Đơn hàng: {totalOrders} (Hoàn thành: {completedOrders}, Chờ: {pendingOrders}, Giao: {shippedOrders}, Hủy: {cancelledOrders})");
            sb.AppendLine(includeFinancialSensitive
                ? $"- Doanh thu: {totalRevenue.ToString("N0", vi)} đ | Giá vốn: {totalCogs.ToString("N0", vi)} đ | Lợi nhuận gộp: {grossProfit.ToString("N0", vi)} đ"
                : $"- Doanh thu: {totalRevenue.ToString("N0", vi)} đ");
            sb.AppendLine($"- Công nợ phải thu: {totalDebt.ToString("N0", vi)} đ");
            sb.AppendLine($"- Khách hàng: {customersCount} | NCC: {suppliersCount} | Danh mục: {categoriesCount} | Nhân sự: {usersCount}");
            sb.AppendLine();

            sb.AppendLine("[2. DANH MỤC HÀNG HÓA]");
            foreach (var c in categories)
            {
                sb.AppendLine($"- {c.Name}: {catProductCounts.GetValueOrDefault(c.Id, 0)} SP");
            }
            sb.AppendLine();

            sb.AppendLine("[3. CẢNH BÁO TỒN KHO THẤP]");
            if (lowStockList.Count == 0) sb.AppendLine("- Không có mặt hàng dưới định mức.");
            else
            {
                foreach (var p in lowStockList)
                {
                    sb.AppendLine($"- [{p.Sku}] {p.Name}: Tồn {p.StockQuantity}/{p.MinStockLevel} | Giá {p.Price.ToString("N0", vi)}đ");
                }
            }
            sb.AppendLine();

            sb.AppendLine("[4. CẢNH BÁO HẠN SỬ DỤNG (<= 30 NGÀY / HẾT HẠN)]");
            if (expiringList.Count == 0) sb.AppendLine("- Không có sản phẩm cận hạn hoặc hết hạn.");
            else
            {
                foreach (var p in expiringList)
                {
                    var daysLeft = (int)Math.Floor((p.ExpiryDate!.Value.Date - nowVn.Date).TotalDays);
                    var status = daysLeft < 0 ? $"HẾT HẠN {-daysLeft} ngày" : $"Còn {daysLeft} ngày";
                    sb.AppendLine($"- [{p.Sku}] {p.Name}: HSD {p.ExpiryDate:dd/MM/yyyy} ({status}) | Tồn {p.StockQuantity}");
                }
            }
            sb.AppendLine();

            sb.AppendLine("[5. SẢN PHẨM TIÊU BIỂU (TỐI ĐA 35)]");
            foreach (var p in sampleProducts)
            {
                catMap.TryGetValue(p.CategoryId, out var catName);
                var expStr = p.ExpiryDate.HasValue ? $"|HSD:{p.ExpiryDate:dd/MM/yy}" : "";
                sb.AppendLine($"- [{p.Sku}] {p.Name} ({catName ?? "Khác"}) | Tồn:{p.StockQuantity}/{p.MinStockLevel} | Bán:{p.Price.ToString("N0", vi)}{expStr}");
            }
            sb.AppendLine();

            sb.AppendLine("[6. 10 ĐƠN HÀNG GẦN NHẤT]");
            foreach (var o in recentOrders)
            {
                recentCustMap.TryGetValue(o.CustomerId, out var custName);
                var debt = Math.Max(0, o.TotalAmount - o.PaidAmount);
                var itemsDesc = recentItemsByOrder.TryGetValue(o.Id, out var oItems)
                    ? string.Join(", ", oItems.Select(i => $"{(recentProdNameMap.TryGetValue(i.ProductId, out var pn) ? pn : $"SP#{i.ProductId}")} x{i.Quantity}"))
                    : "";
                sb.AppendLine($"- #{o.Id} {o.OrderDate.AddHours(7):dd/MM HH:mm} | KH:{custName ?? $"#{o.CustomerId}"} | {o.Status} | Tổng:{o.TotalAmount.ToString("N0", vi)} | Nợ:{debt.ToString("N0", vi)} | [{itemsDesc}]");
            }
            sb.AppendLine();

            sb.AppendLine("[7. 8 PHIẾU KHO GẦN NHẤT]");
            foreach (var v in vouchers)
            {
                var amountPart = includeFinancialSensitive ? $" | {v.TotalAmount.ToString("N0", vi)}đ" : string.Empty;
                sb.AppendLine($"- {v.VoucherNumber}({v.Type}) {v.VoucherDate.AddHours(7):dd/MM} | {v.PartnerName ?? "--"} | SL:{v.TotalQuantity}{amountPart}");
            }
            sb.AppendLine();

            sb.AppendLine("[8. TOP KHÁCH HÀNG & NCC]");
            foreach (var c in topCustomers)
            {
                var custDebt = Math.Max(0m, topCustDebtMap.GetValueOrDefault(c.Id, 0m) - topCustReturnMap.GetValueOrDefault(c.Id, 0m));
                var phoneDisplay = anonymizePii ? PiiMasker.MaskPhone(c.Phone) : c.Phone;
                sb.AppendLine($"- KH {c.Name} ({phoneDisplay}) | Mua:{c.TotalPurchased.ToString("N0", vi)} | Nợ:{custDebt.ToString("N0", vi)}");
            }
            foreach (var s in suppliers)
            {
                var supPhone = anonymizePii ? PiiMasker.MaskPhone(s.Phone) : s.Phone;
                sb.AppendLine($"- NCC {s.Name} ({supPhone})");
            }
            sb.AppendLine();

            if (includeFinancialSensitive)
            {
                sb.AppendLine("[9. NHÂN SỰ]");
                foreach (var u in usersList)
                {
                    var emailDisplay = anonymizePii ? PiiMasker.MaskEmail(u.Email) : u.Email;
                    sb.AppendLine($"- {u.Name} ({emailDisplay}) - {u.Role}");
                }
            }

            var stats = new ChatStatsDto
            {
                TotalProducts = totalProducts,
                TotalStockQty = totalStockQty,
                LowStockCount = lowStockCount,
                ExpiringCount = expiringCount,
                PendingOrders = pendingOrders,
                TotalDebt = totalDebt
            };

            return (sb.ToString(), stats);
        }
    }
}
