using KhoBackend.Data;
using KhoBackend.DTOs.Dashboard;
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
            var todayUtc = DateTime.UtcNow.Date;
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

            // 2. Truy vấn Orders có lọc fromDate/toDate (nếu có) và tổng hợp trên SQL Server
            var ordersBaseQuery = _context.Orders.AsNoTracking();
            if (fromDate.HasValue)
            {
                var fromBound = fromDate.Value.Date;
                ordersBaseQuery = ordersBaseQuery.Where(o => o.OrderDate >= fromBound);
            }
            if (toDate.HasValue)
            {
                var toBound = toDate.Value.Date.AddDays(1);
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

            // 3. Giá vốn hàng bán (COGS) tính trực tiếp trên SQL Server
            var totalCostOfGoodsSold = await (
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

            var grossProfit = totalRevenue - totalCostOfGoodsSold;
            var profitMargin = totalRevenue > 0m ? Math.Round((grossProfit / totalRevenue) * 100m, 1) : 0m;

            // 4. Biểu đồ doanh thu GROUP BY theo ngày trên SQL Server (mặc định 7 ngày hoặc tối đa 31 ngày theo bộ lọc)
            var chartEnd = (toDate?.Date) ?? todayUtc;
            var chartStart = (fromDate?.Date) ?? chartEnd.AddDays(-6);
            if (chartStart > chartEnd)
            {
                (chartStart, chartEnd) = (chartEnd, chartStart);
            }
            if ((chartEnd - chartStart).TotalDays > 30)
            {
                chartStart = chartEnd.AddDays(-30);
            }
            var chartEndExclusive = chartEnd.AddDays(1);

            var rawDaily = await _context.Orders
                .AsNoTracking()
                .Where(o => o.Status != "CANCELLED" && o.OrderDate >= chartStart && o.OrderDate < chartEndExclusive)
                .GroupBy(o => o.OrderDate.Date)
                .Select(g => new
                {
                    Date = g.Key,
                    Revenue = g.Sum(o => (decimal?)o.TotalAmount) ?? 0m,
                    OrderCount = g.Count()
                })
                .ToListAsync(cancellationToken);

            var dailyMap = rawDaily.ToDictionary(x => x.Date);
            var dayCount = (int)(chartEnd - chartStart).TotalDays + 1;
            var revenueChartPoints = new List<DashboardRevenuePointDto>(dayCount);
            for (int i = 0; i < dayCount; i++)
            {
                var dt = chartStart.AddDays(i);
                dailyMap.TryGetValue(dt, out var pt);
                revenueChartPoints.Add(new DashboardRevenuePointDto
                {
                    Date = dt.ToString("yyyy-MM-dd"),
                    Label = dt.ToString("dd/MM"),
                    DayOfWeek = FormatVietnameseWeekday(dt.DayOfWeek),
                    Revenue = pt?.Revenue ?? 0m,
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

            // 6. Top 5 bán chạy (SQL GROUP BY + TOP 5)
            var topSellingProducts = await (
                from oi in _context.OrderItems.AsNoTracking()
                join o in ordersBaseQuery on oi.OrderId equals o.Id
                where o.Status != "CANCELLED"
                group oi by oi.ProductId into g
                orderby g.Sum(x => x.Quantity) descending
                select new
                {
                    ProductId = g.Key,
                    TotalSold = g.Sum(x => x.Quantity),
                    TotalRevenue = g.Sum(x => (decimal?)(x.Quantity * x.Price)) ?? 0m
                })
                .Take(5)
                .Join(_context.Products.AsNoTracking(),
                    t => t.ProductId,
                    p => p.Id,
                    (t, p) => new DashboardTopSellingItemDto
                    {
                        ProductId = p.Id,
                        ProductName = p.Name,
                        ProductSku = p.Sku,
                        TotalSold = t.TotalSold,
                        TotalRevenue = t.TotalRevenue
                    })
                .OrderByDescending(x => x.TotalSold)
                .ToListAsync(cancellationToken);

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
