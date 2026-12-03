using KhoBackend.Models;
using KhoBackend.Services.Implementations;

namespace KhoBackend.Tests
{
    public class ReportServiceTests
    {
        [Fact]
        public async Task GetOverviewReportAsync_ComputesRevenueOrderCountsAndInventoryValue()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                var category = new Category { Name = "Gia dụng", Description = "Test" };
                var customer = new Customer { Name = "Khách A", Phone = "0909000111" };
                db.Context.Categories.Add(category);
                db.Context.Customers.Add(customer);
                await db.Context.SaveChangesAsync();

                var p1 = new Product
                {
                    Sku = "RPT-01",
                    Name = "SP 1",
                    CategoryId = category.Id,
                    StockQuantity = 10,
                    MinStockLevel = 2,
                    Price = 100000,
                    CostPrice = 60000
                };
                var p2 = new Product
                {
                    Sku = "RPT-02",
                    Name = "SP 2",
                    CategoryId = category.Id,
                    StockQuantity = 5,
                    MinStockLevel = 5,
                    Price = 200000,
                    CostPrice = 120000
                };
                db.Context.Products.AddRange(p1, p2);
                await db.Context.SaveChangesAsync();

                db.Context.Orders.AddRange(
                    new Order { CustomerId = customer.Id, Status = "COMPLETED", TotalAmount = 500000, PaidAmount = 500000, OrderDate = DateTime.UtcNow },
                    new Order { CustomerId = customer.Id, Status = "PENDING", TotalAmount = 300000, PaidAmount = 100000, OrderDate = DateTime.UtcNow },
                    new Order { CustomerId = customer.Id, Status = "CANCELLED", TotalAmount = 999000, PaidAmount = 0, OrderDate = DateTime.UtcNow }
                );
                await db.Context.SaveChangesAsync();

                var service = new ReportService(db.Context);
                var report = await service.GetOverviewReportAsync();

                Assert.Equal(800000, report.TotalRevenue);
                Assert.Equal(3, report.TotalOrders);
                Assert.Equal(1, report.CompletedOrders);
                Assert.Equal(1, report.PendingOrders);
                Assert.Equal(15, report.TotalStockQuantity);
                Assert.Equal(2000000, report.TotalInventoryValue);
                Assert.Equal(200000, report.TotalCustomerDebt);
                Assert.Single(report.LowStockProducts);
            }
            finally
            {
                await db.DisposeAsync();
            }
        }
    }
}
