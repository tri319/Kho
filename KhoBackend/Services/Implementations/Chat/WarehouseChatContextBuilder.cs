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
        private static readonly Dictionary<(bool IncludeFinancial, bool AnonymizePii), (DateTime ExpiresUtc, string Text, ChatStatsDto Stats)> _snapshotCache = new();

        public static async Task<(string ContextText, ChatStatsDto Stats)> GetCachedWarehouseContextAsync(
            AppDbContext context,
            bool includeFinancialSensitive,
            bool anonymizePii)
        {
            var cacheKey = (includeFinancialSensitive, anonymizePii);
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
            var nowVn = DateTime.UtcNow.AddHours(7);

            var categories = await context.Categories.AsNoTracking()
                .Select(c => new { c.Id, c.Name })
                .ToListAsync();
            var catMap = categories.ToDictionary(c => c.Id, c => c.Name);

            var products = await context.Products.AsNoTracking()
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

            var customers = await context.Customers.AsNoTracking()
                .Select(c => new { c.Id, c.Name, c.Phone, c.TotalPurchased })
                .OrderByDescending(c => c.TotalPurchased)
                .ToListAsync();
            var custMap = customers.ToDictionary(c => c.Id, c => c.Name);

            var suppliers = await context.Suppliers.AsNoTracking()
                .Select(s => new { s.Id, s.Name, s.Phone })
                .Take(10)
                .ToListAsync();

            var orders = await context.Orders.AsNoTracking()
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
            var activeOrderItems = await context.OrderItems.AsNoTracking()
                .Where(oi => activeOrderIds.Contains(oi.OrderId))
                .Select(oi => new { oi.OrderId, oi.ProductId, oi.Quantity, oi.Price, oi.CostPrice })
                .ToListAsync();

            var vouchers = await context.InventoryVouchers.AsNoTracking()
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

            var usersCount = await context.Users.AsNoTracking().CountAsync();
            var usersList = await context.Users.AsNoTracking()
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
            sb.AppendLine(includeFinancialSensitive
                ? $"- Giá trị kho (giá bán): {totalInvRetail.ToString("N0", vi)} đ | Vốn kho: {totalInvCost.ToString("N0", vi)} đ"
                : $"- Giá trị kho (giá bán): {totalInvRetail.ToString("N0", vi)} đ");
            sb.AppendLine($"- Đơn hàng: {orders.Count} (Hoàn thành: {completedOrders}, Chờ: {pendingOrders}, Giao: {shippedOrders}, Hủy: {cancelledOrders})");
            sb.AppendLine(includeFinancialSensitive
                ? $"- Doanh thu: {totalRevenue.ToString("N0", vi)} đ | Giá vốn: {totalCogs.ToString("N0", vi)} đ | Lợi nhuận gộp: {grossProfit.ToString("N0", vi)} đ"
                : $"- Doanh thu: {totalRevenue.ToString("N0", vi)} đ");
            sb.AppendLine($"- Công nợ phải thu: {totalDebt.ToString("N0", vi)} đ");
            sb.AppendLine($"- Khách hàng: {customers.Count} | NCC: {suppliers.Count} | Danh mục: {categories.Count} | Nhân sự: {usersCount}");
            sb.AppendLine();

            sb.AppendLine("[2. DANH MỤC HÀNG HÓA]");
            foreach (var c in categories)
            {
                sb.AppendLine($"- {c.Name}: {products.Count(p => p.CategoryId == c.Id)} SP");
            }
            sb.AppendLine();

            sb.AppendLine("[3. CẢNH BÁO TỒN KHO THẤP]");
            if (lowStockList.Count == 0) sb.AppendLine("- Không có mặt hàng dưới định mức.");
            else
            {
                foreach (var p in lowStockList.Take(15))
                {
                    sb.AppendLine($"- [{p.Sku}] {p.Name}: Tồn {p.StockQuantity}/{p.MinStockLevel} | Giá {p.Price.ToString("N0", vi)}đ");
                }
            }
            sb.AppendLine();

            sb.AppendLine("[4. CẢNH BÁO HẠN SỬ DỤNG (<= 30 NGÀY / HẾT HẠN)]");
            if (expiringList.Count == 0) sb.AppendLine("- Không có sản phẩm cận hạn hoặc hết hạn.");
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
                LowStockCount = lowStockList.Count,
                ExpiringCount = expiringList.Count,
                PendingOrders = pendingOrders,
                TotalDebt = totalDebt
            };

            return (sb.ToString(), stats);
        }
    }
}
