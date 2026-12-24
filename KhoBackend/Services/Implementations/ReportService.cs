using KhoBackend.Data;
using KhoBackend.DTOs.Reports;
using KhoBackend.Helpers;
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
            // [P2-12]: Aggregate Products directly on SQL Server without loading the full table into RAM.
            var productAgg = await _context.Products.AsNoTracking()
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    TotalProducts = g.Count(),
                    TotalStockQuantity = g.Sum(p => (int?)p.StockQuantity) ?? 0,
                    TotalInventoryValue = g.Sum(p => (decimal?)(p.StockQuantity * p.Price)) ?? 0m,
                    TotalInventoryCostValue = g.Sum(p => (decimal?)(p.StockQuantity * p.CostPrice)) ?? 0m
                })
                .FirstOrDefaultAsync();

            var lowStockProducts = await _context.Products.AsNoTracking()
                .Where(p => p.StockQuantity <= p.MinStockLevel)
                .OrderBy(p => p.StockQuantity)
                .ThenBy(p => p.Id)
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
                .ToListAsync();

            // [P2-15]: Convert Vietnam local date filters (UTC+7) to UTC boundaries.
            var ordersQuery = _context.Orders.AsNoTracking().AsQueryable();
            if (fromDate.HasValue)
            {
                var fromUtc = VnTimeHelper.ToUtcStartOfDay(fromDate.Value);
                ordersQuery = ordersQuery.Where(o => o.OrderDate >= fromUtc);
            }
            if (toDate.HasValue)
            {
                var toUtc = VnTimeHelper.ToUtcExclusiveEndOfDay(toDate.Value);
                ordersQuery = ordersQuery.Where(o => o.OrderDate < toUtc);
            }

            var orderAgg = await ordersQuery
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    TotalOrders = g.Count(),
                    CompletedOrders = g.Count(o => o.Status == "COMPLETED"),
                    PendingOrders = g.Count(o => o.Status == "PENDING"),
                    TotalRevenueRaw = g.Sum(o => o.Status != "CANCELLED" ? (decimal?)o.TotalAmount : 0m) ?? 0m,
                    TotalDebtRaw = g.Sum(o =>
                        o.Status != "CANCELLED" && o.TotalAmount > o.PaidAmount
                            ? (decimal?)(o.TotalAmount - o.PaidAmount)
                            : 0m) ?? 0m,
                    DebtOrdersCountRaw = g.Count(o => o.Status != "CANCELLED" && (o.TotalAmount - o.PaidAmount) > 0.01m)
                })
                .FirstOrDefaultAsync();

            var totalOrders = orderAgg?.TotalOrders ?? 0;
            var totalRevenue = orderAgg?.TotalRevenueRaw ?? 0m;
            var totalCustomerDebt = orderAgg?.TotalDebtRaw ?? 0m;
            var debtOrdersCount = orderAgg?.DebtOrdersCountRaw ?? 0;

            if (totalOrders > 0)
            {
                var returnedOrderRows = await (
                    from r in _context.OrderReturns.AsNoTracking()
                    join o in ordersQuery on r.OrderId equals o.Id
                    where o.Status != "CANCELLED"
                    group r by new { r.OrderId, o.TotalAmount, o.PaidAmount } into g
                    select new
                    {
                        g.Key.TotalAmount,
                        g.Key.PaidAmount,
                        ReturnedAmount = g.Sum(x => x.TotalRefundAmount)
                    })
                    .ToListAsync();

                foreach (var row in returnedOrderRows)
                {
                    var netTotal = Math.Max(0m, row.TotalAmount - row.ReturnedAmount);
                    totalRevenue -= Math.Max(0m, row.TotalAmount - netTotal);

                    var grossDebt = Math.Max(0m, row.TotalAmount - row.PaidAmount);
                    var netDebt = Math.Max(0m, netTotal - row.PaidAmount);
                    totalCustomerDebt -= Math.Max(0m, grossDebt - netDebt);

                    if ((row.TotalAmount - row.PaidAmount) > 0.01m && (netTotal - row.PaidAmount) <= 0.01m)
                    {
                        debtOrdersCount--;
                    }
                }
            }

            totalRevenue = Math.Max(0m, totalRevenue);
            totalCustomerDebt = Math.Max(0m, totalCustomerDebt);
            debtOrdersCount = Math.Max(0, debtOrdersCount);

            var grossCostOfGoodsSold = await (
                from oi in _context.OrderItems.AsNoTracking()
                join o in ordersQuery on oi.OrderId equals o.Id
                join p in _context.Products.AsNoTracking() on oi.ProductId equals p.Id into pj
                from prod in pj.DefaultIfEmpty()
                where o.Status != "CANCELLED"
                select (decimal?)(
                    (oi.CostPrice > 0m
                        ? oi.CostPrice
                        : (prod != null && prod.CostPrice > 0m ? prod.CostPrice : oi.Price * 0.78m))
                    * oi.Quantity)
            ).SumAsync() ?? 0m;

            var returnedRestockedCost = await (
                from ri in _context.OrderReturnItems.AsNoTracking()
                join r in _context.OrderReturns.AsNoTracking() on ri.OrderReturnId equals r.Id
                join o in ordersQuery on r.OrderId equals o.Id
                join p in _context.Products.AsNoTracking() on ri.ProductId equals p.Id into pj
                from prod in pj.DefaultIfEmpty()
                where o.Status != "CANCELLED" && ri.RestockToInventory
                select (decimal?)(
                    (prod != null && prod.CostPrice > 0m ? prod.CostPrice : ri.UnitPrice * 0.78m)
                    * ri.Quantity)
            ).SumAsync() ?? 0m;

            decimal totalCostOfGoodsSold = Math.Max(0m, grossCostOfGoodsSold - returnedRestockedCost);
            decimal grossProfit = totalRevenue - totalCostOfGoodsSold;
            decimal profitMargin = totalRevenue > 0m ? Math.Round((grossProfit / totalRevenue) * 100m, 1) : 0m;

            var soldByProduct = await (
                from oi in _context.OrderItems.AsNoTracking()
                join o in ordersQuery on oi.OrderId equals o.Id
                where o.Status != "CANCELLED"
                group oi by oi.ProductId into g
                select new
                {
                    ProductId = g.Key,
                    GrossSold = g.Sum(x => x.Quantity),
                    GrossRevenue = g.Sum(x => (decimal?)(x.Quantity * x.Price)) ?? 0m
                })
                .ToListAsync();

            var returnedByProduct = await (
                from ri in _context.OrderReturnItems.AsNoTracking()
                join r in _context.OrderReturns.AsNoTracking() on ri.OrderReturnId equals r.Id
                join o in ordersQuery on r.OrderId equals o.Id
                where o.Status != "CANCELLED"
                group ri by ri.ProductId into g
                select new
                {
                    ProductId = g.Key,
                    ReturnedQty = g.Sum(x => x.Quantity),
                    ReturnedRevenue = g.Sum(x => (decimal?)(x.Quantity * x.UnitPrice)) ?? 0m
                })
                .ToDictionaryAsync(x => x.ProductId);

            var topStats = soldByProduct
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

            var topProductIds = topStats.Select(x => x.ProductId).ToList();
            var topProdMeta = topProductIds.Count == 0
                ? new Dictionary<int, (string Name, string Sku)>()
                : await _context.Products.AsNoTracking()
                    .Where(p => topProductIds.Contains(p.Id))
                    .Select(p => new { p.Id, p.Name, p.Sku })
                    .ToDictionaryAsync(p => p.Id, p => (p.Name, p.Sku));

            var topSellingProducts = topStats
                .Select(t =>
                {
                    topProdMeta.TryGetValue(t.ProductId, out var meta);
                    return new TopSellingProductDto
                    {
                        ProductId = t.ProductId,
                        ProductName = meta.Name ?? $"Sản phẩm #{t.ProductId}",
                        ProductSku = meta.Sku ?? string.Empty,
                        TotalSold = t.TotalSold,
                        TotalRevenue = t.TotalRevenue
                    };
                })
                .ToList();

            var chartEndVn = toDate?.Date ?? VnTimeHelper.TodayVn();
            var chartStartVn = chartEndVn.AddDays(-6);
            var chartStartUtc = VnTimeHelper.ToUtcStartOfDay(chartStartVn);
            var chartEndUtcExclusive = VnTimeHelper.ToUtcExclusiveEndOfDay(chartEndVn);

            var rawDaily = await _context.Orders.AsNoTracking()
                .Where(o => o.Status != "CANCELLED" && o.OrderDate >= chartStartUtc && o.OrderDate < chartEndUtcExclusive)
                .GroupBy(o => o.OrderDate.AddHours(7).Date)
                .Select(g => new
                {
                    LocalDate = g.Key,
                    Revenue = g.Sum(o => (decimal?)o.TotalAmount) ?? 0m,
                    OrderCount = g.Count()
                })
                .ToListAsync();

            var dailyReturnedRows = await (
                from r in _context.OrderReturns.AsNoTracking()
                join o in _context.Orders.AsNoTracking() on r.OrderId equals o.Id
                where o.Status != "CANCELLED" && o.OrderDate >= chartStartUtc && o.OrderDate < chartEndUtcExclusive
                group r by new { r.OrderId, o.TotalAmount, LocalDate = o.OrderDate.AddHours(7).Date } into g
                select new
                {
                    g.Key.LocalDate,
                    g.Key.TotalAmount,
                    ReturnedAmount = g.Sum(x => x.TotalRefundAmount)
                })
                .ToListAsync();

            var dailyDeductMap = new Dictionary<DateTime, decimal>();
            foreach (var row in dailyReturnedRows)
            {
                var netTotal = Math.Max(0m, row.TotalAmount - row.ReturnedAmount);
                var revDelta = Math.Max(0m, row.TotalAmount - netTotal);
                dailyDeductMap[row.LocalDate] = dailyDeductMap.GetValueOrDefault(row.LocalDate, 0m) + revDelta;
            }

            var dailyMap = rawDaily.ToDictionary(x => x.LocalDate);
            var dailyRevenueLast7Days = Enumerable.Range(0, 7).Select(offset =>
            {
                var date = chartStartVn.AddDays(offset);
                dailyMap.TryGetValue(date, out var pt);
                var netRev = Math.Max(0m, (pt?.Revenue ?? 0m) - dailyDeductMap.GetValueOrDefault(date, 0m));
                return new DailyRevenueDto
                {
                    Date = date.ToString("dd/MM"),
                    DayOfWeek = date.ToString("ddd"),
                    Revenue = netRev,
                    OrderCount = pt?.OrderCount ?? 0
                };
            }).ToList();

            var totalCustomers = await _context.Customers.AsNoTracking().CountAsync();

            return new OverviewReportDto
            {
                TotalRevenue = totalRevenue,
                TotalCostOfGoodsSold = totalCostOfGoodsSold,
                GrossProfit = grossProfit,
                ProfitMargin = profitMargin,
                TotalOrders = totalOrders,
                CompletedOrders = orderAgg?.CompletedOrders ?? 0,
                PendingOrders = orderAgg?.PendingOrders ?? 0,
                TotalProducts = productAgg?.TotalProducts ?? 0,
                TotalCustomers = totalCustomers,
                TotalStockQuantity = productAgg?.TotalStockQuantity ?? 0,
                TotalInventoryValue = productAgg?.TotalInventoryValue ?? 0m,
                TotalInventoryCostValue = productAgg?.TotalInventoryCostValue ?? 0m,
                TotalCustomerDebt = totalCustomerDebt,
                DebtOrdersCount = debtOrdersCount,
                LowStockProducts = lowStockProducts,
                TopSellingProducts = topSellingProducts,
                DailyRevenueLast7Days = dailyRevenueLast7Days
            };
        }
    }
}
