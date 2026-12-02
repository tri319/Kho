using KhoBackend.Data;
using KhoBackend.DTOs.Reports;
using KhoBackend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations
{
    public class ReportService : IReportService
    {
        private readonly AppDbContext _context;

        public ReportService(AppDbContext context)
        {
            _context = context;
        }

        public Task<OverviewReportDto> GetOverviewReportAsync()
            => GetOverviewReportAsync(null, null);

        public async Task<OverviewReportDto> GetOverviewReportAsync(DateTime? fromDate, DateTime? toDate)
        {
            var products = await _context.Products.AsNoTracking()
                .Select(p => new
                {
                    p.Id,
                    p.Sku,
                    p.Name,
                    p.StockQuantity,
                    p.MinStockLevel,
                    p.Price,
                    p.CostPrice
                })
                .ToListAsync();

            var totalProducts = products.Count;
            var totalStockQuantity = products.Sum(p => p.StockQuantity);
            var totalInventoryValue = products.Sum(p => p.StockQuantity * p.Price);
            var totalInventoryCostValue = products.Sum(p => p.StockQuantity * p.CostPrice);

            var lowStockProducts = products
                .Where(p => p.StockQuantity <= p.MinStockLevel)
                .OrderBy(p => p.StockQuantity)
                .Take(10)
                .Select(p => new LowStockProductDto
                {
                    Id = p.Id,
                    Sku = p.Sku,
                    Name = p.Name,
                    StockQuantity = p.StockQuantity,
                    MinStockLevel = p.MinStockLevel,
                    Price = p.Price,
                    CostPrice = p.CostPrice
                })
                .ToList();

            var prodCostDict = products.ToDictionary(p => p.Id, p => p.CostPrice > 0 ? p.CostPrice : (p.Price * 0.78m));
            var prodNameDict = products.ToDictionary(p => p.Id, p => (p.Name, p.Sku));

            var ordersQuery = _context.Orders.AsNoTracking().AsQueryable();
            if (fromDate.HasValue)
            {
                var fromUtc = fromDate.Value.Date;
                ordersQuery = ordersQuery.Where(o => o.OrderDate >= fromUtc);
            }
            if (toDate.HasValue)
            {
                var toUtc = toDate.Value.Date.AddDays(1);
                ordersQuery = ordersQuery.Where(o => o.OrderDate < toUtc);
            }

            var orders = await ordersQuery
                .Select(o => new
                {
                    o.Id,
                    o.Status,
                    o.TotalAmount,
                    o.PaidAmount,
                    o.OrderDate
                })
                .ToListAsync();

            var totalOrders = orders.Count;
            var completedOrders = orders.Count(o => o.Status == "COMPLETED");
            var pendingOrders = orders.Count(o => o.Status == "PENDING");

            var activeOrders = orders.Where(o => o.Status != "CANCELLED").ToList();
            var totalRevenue = activeOrders.Sum(o => o.TotalAmount);
            var totalCustomerDebt = activeOrders.Sum(o => Math.Max(0, o.TotalAmount - o.PaidAmount));
            var debtOrdersCount = activeOrders.Count(o => (o.TotalAmount - o.PaidAmount) > 0.01m);

            var activeOrderIds = activeOrders.Select(o => o.Id).ToHashSet();
            var activeItems = await _context.OrderItems.AsNoTracking()
                .Where(oi => activeOrderIds.Contains(oi.OrderId))
                .Select(oi => new
                {
                    oi.ProductId,
                    oi.Quantity,
                    oi.Price,
                    oi.CostPrice
                })
                .ToListAsync();

            decimal totalCostOfGoodsSold = activeItems.Sum(oi =>
            {
                var unitCost = oi.CostPrice > 0
                    ? oi.CostPrice
                    : (prodCostDict.TryGetValue(oi.ProductId, out var cp) ? cp : (oi.Price * 0.78m));
                return unitCost * oi.Quantity;
            });

            decimal grossProfit = totalRevenue - totalCostOfGoodsSold;
            decimal profitMargin = totalRevenue > 0 ? Math.Round((grossProfit / totalRevenue) * 100m, 1) : 0m;

            var topSellingProducts = activeItems
                .GroupBy(i => i.ProductId)
                .Select(g =>
                {
                    prodNameDict.TryGetValue(g.Key, out var pInfo);
                    return new TopSellingProductDto
                    {
                        ProductId = g.Key,
                        ProductName = pInfo.Name ?? $"Sản phẩm #{g.Key}",
                        ProductSku = pInfo.Sku ?? "",
                        TotalSold = g.Sum(x => x.Quantity),
                        TotalRevenue = g.Sum(x => x.Quantity * x.Price)
                    };
                })
                .OrderByDescending(x => x.TotalSold)
                .Take(5)
                .ToList();

            var today = (toDate?.Date) ?? DateTime.UtcNow.Date;
            var sevenDaysAgo = today.AddDays(-6);
            var recentOrders = activeOrders.Where(o => o.OrderDate.Date >= sevenDaysAgo).ToList();

            var dailyRevenueLast7Days = Enumerable.Range(0, 7).Select(offset =>
            {
                var date = sevenDaysAgo.AddDays(offset);
                var onDate = recentOrders.Where(o => o.OrderDate.Date == date).ToList();
                return new DailyRevenueDto
                {
                    Date = date.ToString("dd/MM"),
                    DayOfWeek = date.ToString("ddd"),
                    Revenue = onDate.Sum(o => o.TotalAmount),
                    OrderCount = onDate.Count
                };
            }).ToList();

            var totalCustomers = await _context.Customers.CountAsync();

            return new OverviewReportDto
            {
                TotalRevenue = totalRevenue,
                TotalCostOfGoodsSold = totalCostOfGoodsSold,
                GrossProfit = grossProfit,
                ProfitMargin = profitMargin,
                TotalOrders = totalOrders,
                CompletedOrders = completedOrders,
                PendingOrders = pendingOrders,
                TotalProducts = totalProducts,
                TotalCustomers = totalCustomers,
                TotalStockQuantity = totalStockQuantity,
                TotalInventoryValue = totalInventoryValue,
                TotalInventoryCostValue = totalInventoryCostValue,
                TotalCustomerDebt = totalCustomerDebt,
                DebtOrdersCount = debtOrdersCount,
                LowStockProducts = lowStockProducts,
                TopSellingProducts = topSellingProducts,
                DailyRevenueLast7Days = dailyRevenueLast7Days
            };
        }
    }
}
