using KhoBackend.Data;
using KhoBackend.DTOs.Dashboard;
using KhoBackend.Helpers;
using KhoBackend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations
{
    /// <summary>
    /// Tổng hợp toàn bộ chỉ số Dashboard, biểu đồ và TOP 8 cảnh báo/đơn hàng
    /// trực tiếp bằng truy vấn SQL (COUNT, SUM, GROUP BY, TOP) trên SQL Server với AsNoTracking(),
    /// tuyệt đối không nạp toàn bộ bảng Products/Orders lên RAM ứng dụng.
    /// </summary>
    public class DashboardService : IDashboardService
    {
        private readonly AppDbContext _context;

        public DashboardService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<DashboardSummaryDto> GetSummaryAsync(
            DateTime? fromDate = null,
            DateTime? toDate = null,
            CancellationToken cancellationToken = default)
        {
            var todayVn = VnTimeHelper.TodayVn();
            var todayUtc = VnTimeHelper.ToUtcStartOfDay(todayVn);
            var expiry30Limit = todayUtc.AddDays(30);
            var expiry45Limit = todayUtc.AddDays(45);
            var aging40Cutoff = todayUtc.AddDays(-40);

            // 1. Thống kê tổng hợp bảng Products trong 1 truy vấn SQL duy nhất
            var productAgg = await _context.Products
                .AsNoTracking()
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    TotalProducts = g.Count(),
                    TotalStockQuantity = g.Sum(p => (int?)p.StockQuantity) ?? 0,
                    TotalInventoryValue = g.Sum(p => (decimal?)(p.Price * p.StockQuantity)) ?? 0m,
                    TotalInventoryCostValue = g.Sum(p => (decimal?)(p.CostPrice * p.StockQuantity)) ?? 0m,
                    LowStockCount = g.Count(p => p.StockQuantity <= p.MinStockLevel),
                    ExpiredCount = g.Count(p => p.ExpiryDate != null && p.ExpiryDate < todayUtc),
                    ExpiringSoonCount = g.Count(p => p.ExpiryDate != null && p.ExpiryDate >= todayUtc && p.ExpiryDate <= expiry30Limit),
                    AgingStockCount = g.Count(p => p.ExpiryDate == null && p.CreatedAt <= aging40Cutoff)
                })
                .FirstOrDefaultAsync(cancellationToken);

            var totalProducts = productAgg?.TotalProducts ?? 0;
            var totalStockQuantity = productAgg?.TotalStockQuantity ?? 0;
            var totalInventoryValue = productAgg?.TotalInventoryValue ?? 0m;
            var totalInventoryCostValue = productAgg?.TotalInventoryCostValue ?? 0m;
            var lowStockCount = productAgg?.LowStockCount ?? 0;
            var expiredCount = productAgg?.ExpiredCount ?? 0;
            var expiringSoonCount = productAgg?.ExpiringSoonCount ?? 0;
            var agingStockCount = productAgg?.AgingStockCount ?? 0;

            // 2. Truy vấn Orders có lọc fromDate/toDate (quy đổi UTC+7 -> UTC) và tổng hợp trên SQL Server
            var ordersBaseQuery = _context.Orders.AsNoTracking();
            if (fromDate.HasValue)
            {
                var fromBound = VnTimeHelper.ToUtcStartOfDay(fromDate.Value);
                ordersBaseQuery = ordersBaseQuery.Where(o => o.OrderDate >= fromBound);
            }
            if (toDate.HasValue)
            {
                var toBound = VnTimeHelper.ToUtcExclusiveEndOfDay(toDate.Value);
                ordersBaseQuery = ordersBaseQuery.Where(o => o.OrderDate < toBound);
            }

            var orderAgg = await ordersBaseQuery
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    TotalOrders = g.Count(),
                    CompletedOrders = g.Count(o => o.Status == "COMPLETED"),
                    PendingOrders = g.Count(o => o.Status == "PENDING"),
                    CancelledOrders = g.Count(o => o.Status == "CANCELLED"),
                    TotalRevenue = g.Sum(o => o.Status != "CANCELLED" ? (decimal?)o.TotalAmount : 0m) ?? 0m,
                    CompletedRevenue = g.Sum(o => o.Status == "COMPLETED" ? (decimal?)o.TotalAmount : 0m) ?? 0m,
                    TotalPaidAmount = g.Sum(o => o.Status != "CANCELLED" ? (decimal?)o.PaidAmount : 0m) ?? 0m,
                    TotalCustomerDebt = g.Sum(o =>
                        o.Status != "CANCELLED" && o.TotalAmount > o.PaidAmount
                            ? (decimal?)(o.TotalAmount - o.PaidAmount)
                            : 0m) ?? 0m,
                    DebtOrdersCount = g.Count(o => o.Status != "CANCELLED" && (o.TotalAmount - o.PaidAmount) > 0.01m)
                })
                .FirstOrDefaultAsync(cancellationToken);

            var totalOrders = orderAgg?.TotalOrders ?? 0;
            var completedOrders = orderAgg?.CompletedOrders ?? 0;
            var pendingOrders = orderAgg?.PendingOrders ?? 0;
            var cancelledOrders = orderAgg?.CancelledOrders ?? 0;
            var totalRevenue = orderAgg?.TotalRevenue ?? 0m;
            var completedRevenue = orderAgg?.CompletedRevenue ?? 0m;
            var totalPaidAmount = orderAgg?.TotalPaidAmount ?? 0m;
            var totalCustomerDebt = orderAgg?.TotalCustomerDebt ?? 0m;
            var debtOrdersCount = orderAgg?.DebtOrdersCount ?? 0;

            var returnedOrderSummaries = totalOrders == 0
                ? new List<(string Status, decimal TotalAmount, decimal PaidAmount, DateTime OrderDay, decimal ReturnedAmount)>()
                : (await (
                    from r in _context.OrderReturns.AsNoTracking()
                    join o in ordersBaseQuery on r.OrderId equals o.Id
                    where o.Status != "CANCELLED"
                    group r by new { r.OrderId, o.Status, o.TotalAmount, o.PaidAmount, OrderDay = o.OrderDate.Date } into g
                    select new
                    {
                        g.Key.Status,
                        g.Key.TotalAmount,
                        g.Key.PaidAmount,
                        g.Key.OrderDay,
                        ReturnedAmount = g.Sum(x => x.TotalRefundAmount)
                    })
                    .ToListAsync(cancellationToken))
                    .Select(x => (x.Status, x.TotalAmount, x.PaidAmount, x.OrderDay, x.ReturnedAmount))
                    .ToList();

            foreach (var row in returnedOrderSummaries)
            {
                var netTotal = Math.Max(0m, row.TotalAmount - row.ReturnedAmount);
                var revDelta = Math.Max(0m, row.TotalAmount - netTotal);
                totalRevenue -= revDelta;
                if (row.Status == "COMPLETED")
                {
                    completedRevenue -= revDelta;
                }

                var grossDebt = Math.Max(0m, row.TotalAmount - row.PaidAmount);
                var netDebt = Math.Max(0m, netTotal - row.PaidAmount);
                totalCustomerDebt -= Math.Max(0m, grossDebt - netDebt);

                if ((row.TotalAmount - row.PaidAmount) > 0.01m && (netTotal - row.PaidAmount) <= 0.01m)
                {
                    debtOrdersCount--;
                }
            }

            totalRevenue = Math.Max(0m, totalRevenue);
            completedRevenue = Math.Max(0m, completedRevenue);
            totalCustomerDebt = Math.Max(0m, totalCustomerDebt);
            debtOrdersCount = Math.Max(0, debtOrdersCount);

            // 3. Giá vốn hàng bán (COGS) tính trực tiếp trên SQL Server (hoàn nhập lại giá vốn với hàng lành được nhập kho hoàn trả)
            var grossCostOfGoodsSold = await (
                from oi in _context.OrderItems.AsNoTracking()
                join o in ordersBaseQuery on oi.OrderId equals o.Id
                join p in _context.Products.AsNoTracking() on oi.ProductId equals p.Id into pj
                from prod in pj.DefaultIfEmpty()
                where o.Status != "CANCELLED"
                select (decimal?)(
                    (oi.CostPrice > 0m
                        ? oi.CostPrice
                        : (prod != null && prod.CostPrice > 0m ? prod.CostPrice : oi.Price * 0.78m))
                    * oi.Quantity)
            ).SumAsync(cancellationToken) ?? 0m;

            var returnedRestockedCost = await (
                from ri in _context.OrderReturnItems.AsNoTracking()
                join r in _context.OrderReturns.AsNoTracking() on ri.OrderReturnId equals r.Id
                join o in ordersBaseQuery on r.OrderId equals o.Id
                join p in _context.Products.AsNoTracking() on ri.ProductId equals p.Id into pj
                from prod in pj.DefaultIfEmpty()
                where o.Status != "CANCELLED" && ri.RestockToInventory
                select (decimal?)(
                    (prod != null && prod.CostPrice > 0m ? prod.CostPrice : ri.UnitPrice * 0.78m)
                    * ri.Quantity)
            ).SumAsync(cancellationToken) ?? 0m;

            var totalCostOfGoodsSold = Math.Max(0m, grossCostOfGoodsSold - returnedRestockedCost);

            var grossProfit = totalRevenue - totalCostOfGoodsSold;
            var profitMargin = totalRevenue > 0m ? Math.Round((grossProfit / totalRevenue) * 100m, 1) : 0m;

            // 4. Biểu đồ doanh thu GROUP BY theo ngày giờ Việt Nam (UTC+7) trên SQL Server
            var chartEnd = (toDate?.Date) ?? todayVn;
            var chartStart = (fromDate?.Date) ?? chartEnd.AddDays(-6);
            if (chartStart > chartEnd)
            {
                (chartStart, chartEnd) = (chartEnd, chartStart);
            }
            if ((chartEnd - chartStart).TotalDays > 30)
            {
                chartStart = chartEnd.AddDays(-30);
            }
            var chartStartUtc = VnTimeHelper.ToUtcStartOfDay(chartStart);
            var chartEndExclusiveUtc = VnTimeHelper.ToUtcExclusiveEndOfDay(chartEnd);

            var rawDaily = await _context.Orders
                .AsNoTracking()
                .Where(o => o.Status != "CANCELLED" && o.OrderDate >= chartStartUtc && o.OrderDate < chartEndExclusiveUtc)
                .GroupBy(o => o.OrderDate.AddHours(7).Date)
                .Select(g => new
                {
                    Date = g.Key,
                    Revenue = g.Sum(o => (decimal?)o.TotalAmount) ?? 0m,
                    OrderCount = g.Count()
                })
                .ToListAsync(cancellationToken);

            var chartReturnedByDay = await (
                from r in _context.OrderReturns.AsNoTracking()
                join o in _context.Orders.AsNoTracking() on r.OrderId equals o.Id
                where o.Status != "CANCELLED" && o.OrderDate >= chartStartUtc && o.OrderDate < chartEndExclusiveUtc
                group r by new { r.OrderId, o.TotalAmount, OrderDay = o.OrderDate.AddHours(7).Date } into g
                select new
                {
                    g.Key.OrderDay,
                    g.Key.TotalAmount,
                    ReturnedAmount = g.Sum(x => x.TotalRefundAmount)
                })
                .ToListAsync(cancellationToken);

            var chartDeductMap = new Dictionary<DateTime, decimal>();
            foreach (var row in chartReturnedByDay)
            {
                var netTotal = Math.Max(0m, row.TotalAmount - row.ReturnedAmount);
                var revDelta = Math.Max(0m, row.TotalAmount - netTotal);
                chartDeductMap[row.OrderDay] = chartDeductMap.GetValueOrDefault(row.OrderDay, 0m) + revDelta;
            }

            var dailyMap = rawDaily.ToDictionary(x => x.Date);
            var dayCount = (int)(chartEnd - chartStart).TotalDays + 1;
            var revenueChartPoints = new List<DashboardRevenuePointDto>(dayCount);
            for (int i = 0; i < dayCount; i++)
            {
                var dt = chartStart.AddDays(i);
                dailyMap.TryGetValue(dt, out var pt);
                var netRev = Math.Max(0m, (pt?.Revenue ?? 0m) - chartDeductMap.GetValueOrDefault(dt, 0m));
                revenueChartPoints.Add(new DashboardRevenuePointDto
                {
                    Date = dt.ToString("yyyy-MM-dd"),
                    Label = dt.ToString("dd/MM"),
                    DayOfWeek = FormatVietnameseWeekday(dt.DayOfWeek),
                    Revenue = netRev,
                    OrderCount = pt?.OrderCount ?? 0
                });
            }

            // 5. Phân bổ tồn kho theo danh mục bằng GROUP BY SQL
            var categoryStockDistribution = await (
                from p in _context.Products.AsNoTracking()
                join c in _context.Categories.AsNoTracking() on p.CategoryId equals c.Id into cj
                from cat in cj.DefaultIfEmpty()
                group p by new { p.CategoryId, CategoryName = cat != null ? cat.Name : "Khác" } into g
                orderby g.Sum(x => x.StockQuantity) descending
                select new DashboardCategoryStockDto
                {
                    CategoryId = g.Key.CategoryId,
                    CategoryName = g.Key.CategoryName,
                    ProductCount = g.Count(),
                    TotalStockQuantity = g.Sum(x => x.StockQuantity),
                    TotalInventoryCostValue = g.Sum(x => (decimal?)(x.CostPrice * x.StockQuantity)) ?? 0m
                })
                .ToListAsync(cancellationToken);

            // 6. Top 5 bán chạy (SQL GROUP BY trừ số lượng/doanh thu đã hoàn trả + TOP 5)
            var soldByProduct = await (
                from oi in _context.OrderItems.AsNoTracking()
                join o in ordersBaseQuery on oi.OrderId equals o.Id
                where o.Status != "CANCELLED"
                group oi by oi.ProductId into g
                select new
                {
                    ProductId = g.Key,
                    GrossSold = g.Sum(x => x.Quantity),
                    GrossRevenue = g.Sum(x => (decimal?)(x.Quantity * x.Price)) ?? 0m
                })
                .ToListAsync(cancellationToken);

            var returnedByProduct = await (
                from ri in _context.OrderReturnItems.AsNoTracking()
                join r in _context.OrderReturns.AsNoTracking() on ri.OrderReturnId equals r.Id
                join o in ordersBaseQuery on r.OrderId equals o.Id
                where o.Status != "CANCELLED"
                group ri by ri.ProductId into g
                select new
                {
                    ProductId = g.Key,
                    ReturnedQty = g.Sum(x => x.Quantity),
                    ReturnedRevenue = g.Sum(x => (decimal?)(x.Quantity * x.UnitPrice)) ?? 0m
                })
                .ToDictionaryAsync(x => x.ProductId, cancellationToken);

            var netTopStats = soldByProduct
                .Select(s =>
                {
                    returnedByProduct.TryGetValue(s.ProductId, out var ret);
                    return new
                    {
                        s.ProductId,
                        TotalSold = s.GrossSold - (ret?.ReturnedQty ?? 0),
                        TotalRevenue = Math.Max(0m, s.GrossRevenue - (ret?.ReturnedRevenue ?? 0m))
                    };
                })
                .Where(x => x.TotalSold > 0)
                .OrderByDescending(x => x.TotalSold)
                .ThenByDescending(x => x.TotalRevenue)
                .Take(5)
                .ToList();

            var topProductIds = netTopStats.Select(x => x.ProductId).ToList();
            var topProductMeta = topProductIds.Count == 0
                ? new Dictionary<int, (string Name, string Sku)>()
                : await _context.Products
                    .AsNoTracking()
                    .Where(p => topProductIds.Contains(p.Id))
                    .Select(p => new { p.Id, p.Name, p.Sku })
                    .ToDictionaryAsync(p => p.Id, p => (p.Name, p.Sku), cancellationToken);

            var topSellingProducts = netTopStats
                .Select(t =>
                {
                    topProductMeta.TryGetValue(t.ProductId, out var meta);
                    return new DashboardTopSellingItemDto
                    {
                        ProductId = t.ProductId,
                        ProductName = meta.Name ?? $"Sản phẩm #{t.ProductId}",
                        ProductSku = meta.Sku ?? string.Empty,
                        TotalSold = t.TotalSold,
                        TotalRevenue = t.TotalRevenue
                    };
                })
                .ToList();

            // 7. TOP 8 sản phẩm sắp hết tồn / cận hạn khẩn cấp nhất
            var lowStockUrgentProducts = await _context.Products
                .AsNoTracking()
                .Where(p => p.StockQuantity <= p.MinStockLevel || (p.ExpiryDate != null && p.ExpiryDate <= expiry30Limit))
                .OrderBy(p => p.StockQuantity <= p.MinStockLevel ? 0 : 1)
                .ThenBy(p => p.StockQuantity)
                .ThenBy(p => p.ExpiryDate ?? DateTime.MaxValue)
                .ThenBy(p => p.Id)
                .Take(8)
                .Select(p => new DashboardUrgentProductDto
                {
                    Id = p.Id,
                    Sku = p.Sku,
                    Name = p.Name,
                    StockQuantity = p.StockQuantity,
                    MinStockLevel = p.MinStockLevel,
                    Price = p.Price,
                    CostPrice = p.CostPrice,
                    ExpiryDate = p.ExpiryDate,
                    CreatedAt = p.CreatedAt
                })
                .ToListAsync(cancellationToken);

            // TOP 8 cảnh báo hạn sử dụng (<= 45 ngày hoặc đã hết hạn)
            var expiringUrgentProducts = await _context.Products
                .AsNoTracking()
                .Where(p => p.ExpiryDate != null && p.ExpiryDate <= expiry45Limit)
                .OrderBy(p => p.ExpiryDate)
                .ThenBy(p => p.Id)
                .Take(8)
                .Select(p => new DashboardUrgentProductDto
                {
                    Id = p.Id,
                    Sku = p.Sku,
                    Name = p.Name,
                    StockQuantity = p.StockQuantity,
                    MinStockLevel = p.MinStockLevel,
                    Price = p.Price,
                    CostPrice = p.CostPrice,
                    ExpiryDate = p.ExpiryDate,
                    CreatedAt = p.CreatedAt
                })
                .ToListAsync(cancellationToken);

            // TOP 8 hàng tồn lâu (> 40 ngày, không có HSD)
            var agingUrgentProducts = await _context.Products
                .AsNoTracking()
                .Where(p => p.ExpiryDate == null && p.CreatedAt <= aging40Cutoff)
                .OrderBy(p => p.CreatedAt)
                .ThenBy(p => p.Id)
                .Take(8)
                .Select(p => new DashboardUrgentProductDto
                {
                    Id = p.Id,
                    Sku = p.Sku,
                    Name = p.Name,
                    StockQuantity = p.StockQuantity,
                    MinStockLevel = p.MinStockLevel,
                    Price = p.Price,
                    CostPrice = p.CostPrice,
                    ExpiryDate = p.ExpiryDate,
                    CreatedAt = p.CreatedAt
                })
                .ToListAsync(cancellationToken);

            EnrichUrgentProducts(lowStockUrgentProducts, todayUtc);
            EnrichUrgentProducts(expiringUrgentProducts, todayUtc);
            EnrichUrgentProducts(agingUrgentProducts, todayUtc);

            // 8. TOP 8 đơn hàng gần đây nhất
            var recentOrders = await ordersBaseQuery
                .OrderByDescending(o => o.OrderDate)
                .ThenByDescending(o => o.Id)
                .Take(8)
                .Select(o => new DashboardRecentOrderDto
                {
                    Id = o.Id,
                    CustomerId = o.CustomerId,
                    CustomerName = o.Customer != null ? o.Customer.Name : $"Khách #{o.CustomerId}",
                    CustomerPhone = o.Customer != null ? o.Customer.Phone : null,
                    OrderDate = o.OrderDate,
                    Status = o.Status,
                    TotalAmount = o.TotalAmount,
                    PaidAmount = o.PaidAmount
                })
                .ToListAsync(cancellationToken);

            var totalCustomers = await _context.Customers.AsNoTracking().CountAsync(cancellationToken);

            return new DashboardSummaryDto
            {
                TotalProducts = totalProducts,
                TotalStockQuantity = totalStockQuantity,
                TotalInventoryValue = totalInventoryValue,
                TotalInventoryCostValue = totalInventoryCostValue,
                LowStockCount = lowStockCount,
                ExpiringSoonCount = expiringSoonCount,
                ExpiredCount = expiredCount,
                ExpiringOrExpiredCount = expiringSoonCount + expiredCount,
                AgingStockCount = agingStockCount,

                TotalOrders = totalOrders,
                CompletedOrders = completedOrders,
                PendingOrders = pendingOrders,
                CancelledOrders = cancelledOrders,
                TotalCustomers = totalCustomers,

                TotalRevenue = totalRevenue,
                CompletedRevenue = completedRevenue,
                TotalPaidAmount = totalPaidAmount,
                TotalCustomerDebt = totalCustomerDebt,
                DebtOrdersCount = debtOrdersCount,
                TotalCostOfGoodsSold = totalCostOfGoodsSold,
                GrossProfit = grossProfit,
                ProfitMargin = profitMargin,

                RevenueChartPoints = revenueChartPoints,
                CategoryStockDistribution = categoryStockDistribution,
                TopSellingProducts = topSellingProducts,
                LowStockUrgentProducts = lowStockUrgentProducts,
                ExpiringUrgentProducts = expiringUrgentProducts,
                AgingUrgentProducts = agingUrgentProducts,
                RecentOrders = recentOrders
            };
        }

        private static void EnrichUrgentProducts(List<DashboardUrgentProductDto> items, DateTime todayUtc)
        {
            foreach (var item in items)
            {
                item.DaysInStock = Math.Max(0, (int)(todayUtc - item.CreatedAt.Date).TotalDays);
                if (item.ExpiryDate.HasValue)
                {
                    var days = (int)(item.ExpiryDate.Value.Date - todayUtc).TotalDays;
                    item.RemainingDays = days;
                    item.IsExpired = days < 0;
                    item.IsExpiringSoon = days >= 0 && days <= 30;
                }
            }
        }

        private static string FormatVietnameseWeekday(DayOfWeek dayOfWeek) => dayOfWeek switch
        {
            DayOfWeek.Monday => "T2",
            DayOfWeek.Tuesday => "T3",
            DayOfWeek.Wednesday => "T4",
            DayOfWeek.Thursday => "T5",
            DayOfWeek.Friday => "T6",
            DayOfWeek.Saturday => "T7",
            DayOfWeek.Sunday => "CN",
            _ => ""
        };
    }
}
