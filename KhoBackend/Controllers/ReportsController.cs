using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using KhoBackend.Data;

namespace KhoBackend.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class ReportsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public ReportsController(AppDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Báo cáo tổng quan hoạt động kinh doanh, tồn kho và xu hướng doanh thu (Tối ưu hóa siêu tốc AsNoTracking)
        /// </summary>
        [HttpGet("Overview")]
        public async Task<IActionResult> GetOverviewReport()
        {
            // 1. Tải danh sách sản phẩm dạng AsNoTracking (chỉ lấy các trường cần thiết)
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
            var totalInventoryValue = products.Sum(p => (double)p.StockQuantity * p.Price);
            var totalInventoryCostValue = products.Sum(p => (double)p.StockQuantity * p.CostPrice);

            var lowStockProducts = products
                .Where(p => p.StockQuantity <= p.MinStockLevel)
                .OrderBy(p => p.StockQuantity)
                .Take(10)
                .ToList();

            var prodCostDict = products.ToDictionary(p => p.Id, p => p.CostPrice > 0 ? p.CostPrice : (p.Price * 0.78));
            var prodNameDict = products.ToDictionary(p => p.Id, p => (p.Name, p.Sku));

            // 2. Tải danh sách đơn hàng dạng AsNoTracking
            var orders = await _context.Orders.AsNoTracking()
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
            var debtOrdersCount = activeOrders.Count(o => (o.TotalAmount - o.PaidAmount) > 0.01);

            // 3. Tải các chi tiết đơn hàng của các đơn không bị hủy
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

            double totalCostOfGoodsSold = activeItems.Sum(oi =>
            {
                var unitCost = oi.CostPrice > 0 
                    ? oi.CostPrice 
                    : (prodCostDict.TryGetValue(oi.ProductId, out var cp) ? cp : (oi.Price * 0.78));
                return unitCost * oi.Quantity;
            });

            double grossProfit = totalRevenue - totalCostOfGoodsSold;
            double profitMargin = totalRevenue > 0 ? Math.Round((grossProfit / totalRevenue) * 100, 1) : 0.0;

            // 4. Top 5 sản phẩm bán chạy nhất (tính toán in-memory siêu tốc)
            var topSellingProducts = activeItems
                .GroupBy(i => i.ProductId)
                .Select(g =>
                {
                    prodNameDict.TryGetValue(g.Key, out var pInfo);
                    return new
                    {
                        ProductId = g.Key,
                        ProductName = pInfo.Name ?? $"Sản phẩm #{g.Key}",
                        ProductSku = pInfo.Sku ?? "",
                        TotalSold = g.Sum(x => x.Quantity),
                        TotalRevenue = g.Sum(x => (double)x.Quantity * x.Price)
                    };
                })
                .OrderByDescending(x => x.TotalSold)
                .Take(5)
                .ToList();

            // 5. Xu hướng doanh thu 7 ngày gần nhất (tính trực tiếp từ danh sách activeOrders)
            var today = DateTime.UtcNow.Date;
            var sevenDaysAgo = today.AddDays(-6);
            var recentOrders = activeOrders.Where(o => o.OrderDate.Date >= sevenDaysAgo).ToList();

            var dailyRevenueLast7Days = Enumerable.Range(0, 7).Select(offset =>
            {
                var date = sevenDaysAgo.AddDays(offset);
                var onDate = recentOrders.Where(o => o.OrderDate.Date == date).ToList();
                return new
                {
                    Date = date.ToString("dd/MM"),
                    DayOfWeek = date.ToString("ddd"),
                    Revenue = onDate.Sum(o => o.TotalAmount),
                    OrderCount = onDate.Count
                };
            }).ToList();

            var totalCustomers = await _context.Customers.CountAsync();

            return Ok(new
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
            });
        }
    }
}
