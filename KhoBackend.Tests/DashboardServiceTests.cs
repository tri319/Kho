using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using KhoBackend.Data;
using KhoBackend.DTOs.Dashboard;
using KhoBackend.Models;
using KhoBackend.Services.Implementations;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KhoBackend.Tests
{
    [Collection("EnvDependentTests")]
    public class DashboardServiceTests
    {
        private static WebApplicationFactory<Program> CreateFactory(string dbName, out string connStr)
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("JWT_SECRET_KEY")))
            {
                Environment.SetEnvironmentVariable("JWT_SECRET_KEY", "TestSecretKeyForUnitTestingWhichIsAtLeast32CharsLong!");
            }
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_USER", "dash-admin@kho.test");
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_PASSWORD", "DashAdmin@2026!");

            connStr = SqlServerTestDb.BuildTestConnectionString(dbName);
            var capturedConnStr = connStr;

            return new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
            {
                host.UseEnvironment("Production");
                host.ConfigureAppConfiguration((_, config) =>
                {
                    config.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:DefaultConnection"] = capturedConnStr,
                        ["SeedDemoData"] = "false",
                        ["Jwt:Issuer"] = "KhoAppBackend",
                        ["Jwt:Audience"] = "KhoAppClients"
                    });
                });
            });
        }

        private static async Task CleanupDbAsync(string connStr)
        {
            await SqlServerTestDb.DropDatabaseForceAsync(connStr);
        }

        [Fact]
        public async Task GetSummaryAsync_ComputesExactDecimalMetrics_ExcludesCancelled_AndLimitsTop8()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                var cat = new Category { Name = "Thực phẩm & Công nghệ" };
                var cust = new Customer { Name = "Công ty ABC", Phone = "0901234567" };
                db.Context.Categories.Add(cat);
                db.Context.Customers.Add(cust);
                await db.Context.SaveChangesAsync();

                var today = DateTime.UtcNow.Date;
                var products = new List<Product>();
                for (int i = 1; i <= 12; i++)
                {
                    products.Add(new Product
                    {
                        Sku = $"DASH-{i:D2}",
                        Name = $"Sản phẩm Dashboard {i:D2}",
                        CategoryId = cat.Id,
                        Price = 100.50m * i,
                        CostPrice = 60.25m * i,
                        StockQuantity = i <= 10 ? 1 : 50,
                        MinStockLevel = 5,
                        ExpiryDate = i == 1
                            ? today.AddDays(-2)
                            : (i == 2 ? today.AddDays(10) : null),
                        CreatedAt = today.AddDays(-50)
                    });
                }
                db.Context.Products.AddRange(products);
                await db.Context.SaveChangesAsync();

                decimal expectedRevenue = 0m;
                decimal expectedCompletedRevenue = 0m;
                decimal expectedPaid = 0m;
                int expectedCompleted = 0;
                int expectedPending = 0;
                int expectedCancelled = 0;

                for (int i = 1; i <= 12; i++)
                {
                    var status = i <= 7 ? "COMPLETED" : (i <= 10 ? "PENDING" : "CANCELLED");
                    var total = 1000.25m * i;
                    var paid = status == "CANCELLED" ? 0m : (status == "COMPLETED" ? total : 250.00m);

                    if (status != "CANCELLED")
                    {
                        expectedRevenue += total;
                        expectedPaid += paid;
                    }
                    if (status == "COMPLETED")
                    {
                        expectedCompleted++;
                        expectedCompletedRevenue += total;
                    }
                    else if (status == "PENDING")
                    {
                        expectedPending++;
                    }
                    else
                    {
                        expectedCancelled++;
                    }

                    var targetProd = products[(i - 1) % products.Count];
                    db.Context.Orders.Add(new Order
                    {
                        CustomerId = cust.Id,
                        Status = status,
                        TotalAmount = total,
                        PaidAmount = paid,
                        OrderDate = today.AddHours(i),
                        OrderItems = new List<OrderItem>
                        {
                            new()
                            {
                                ProductId = targetProd.Id,
                                Quantity = 2,
                                Price = total / 2m,
                                CostPrice = targetProd.CostPrice
                            }
                        }
                    });
                }
                await db.Context.SaveChangesAsync();

                var service = new DashboardService(db.Context);
                var summary = await service.GetSummaryAsync();

                Assert.Equal(12, summary.TotalProducts);
                Assert.Equal(110, summary.TotalStockQuantity); // 10*1 + 2*50
                Assert.Equal(10, summary.LowStockCount);
                Assert.Equal(1, summary.ExpiredCount);
                Assert.Equal(1, summary.ExpiringSoonCount);
                Assert.Equal(2, summary.ExpiringOrExpiredCount);
                Assert.Equal(10, summary.AgingStockCount);

                Assert.Equal(12, summary.TotalOrders);
                Assert.Equal(expectedCompleted, summary.CompletedOrders);
                Assert.Equal(expectedPending, summary.PendingOrders);
                Assert.Equal(expectedCancelled, summary.CancelledOrders);
                Assert.Equal(expectedRevenue, summary.TotalRevenue);
                Assert.Equal(expectedCompletedRevenue, summary.CompletedRevenue);
                Assert.Equal(expectedPaid, summary.TotalPaidAmount);
                Assert.Equal(expectedRevenue - expectedPaid, summary.TotalCustomerDebt);

                // Phải giới hạn TOP 8 để giữ JSON siêu nhẹ
                Assert.Equal(8, summary.LowStockUrgentProducts.Count);
                Assert.Equal(8, summary.RecentOrders.Count);
                Assert.Equal(5, summary.TopSellingProducts.Count);
                Assert.Equal(7, summary.RevenueChartPoints.Count);

                // Đơn hàng gần đây phải sắp xếp mới nhất trước
                Assert.True(summary.RecentOrders[0].OrderDate >= summary.RecentOrders[^1].OrderDate);
            }
            finally
            {
                await db.DisposeAsync();
            }
        }

        [Fact]
        public async Task GetSummaryAsync_WithDateRange_FiltersOrdersAndChartPointsAccurately()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                var cust = new Customer { Name = "Khách Filter", Phone = "0908889999" };
                db.Context.Customers.Add(cust);
                await db.Context.SaveChangesAsync();

                var today = DateTime.UtcNow.Date;
                db.Context.Orders.AddRange(
                    new Order { CustomerId = cust.Id, Status = "COMPLETED", TotalAmount = 500000m, PaidAmount = 500000m, OrderDate = today.AddDays(-20) },
                    new Order { CustomerId = cust.Id, Status = "COMPLETED", TotalAmount = 320000m, PaidAmount = 320000m, OrderDate = today.AddDays(-1).AddHours(10) },
                    new Order { CustomerId = cust.Id, Status = "PENDING", TotalAmount = 180000m, PaidAmount = 50000m, OrderDate = today.AddHours(8) },
                    new Order { CustomerId = cust.Id, Status = "CANCELLED", TotalAmount = 999999m, PaidAmount = 0m, OrderDate = today.AddHours(9) }
                );
                await db.Context.SaveChangesAsync();

                var service = new DashboardService(db.Context);
                var filtered = await service.GetSummaryAsync(fromDate: today.AddDays(-3), toDate: today);

                Assert.Equal(3, filtered.TotalOrders);
                Assert.Equal(1, filtered.CompletedOrders);
                Assert.Equal(1, filtered.PendingOrders);
                Assert.Equal(1, filtered.CancelledOrders);
                Assert.Equal(500000m, filtered.TotalRevenue); // 320k + 180k, bỏ qua đơn -20 ngày và CANCELLED
                Assert.Equal(370000m, filtered.TotalPaidAmount);
                Assert.Equal(4, filtered.RevenueChartPoints.Count); // -3, -2, -1, 0
                Assert.Equal(320000m, filtered.RevenueChartPoints.First(x => x.Date == today.AddDays(-1).ToString("yyyy-MM-dd")).Revenue);
                Assert.Equal(180000m, filtered.RevenueChartPoints.First(x => x.Date == today.ToString("yyyy-MM-dd")).Revenue);
            }
            finally
            {
                await db.DisposeAsync();
            }
        }

        [Fact]
        public async Task HttpEndpoint_GetDashboardSummary_RequiresAuth_AndReturnsJsonSummary()
        {
            var dbName = $"KhoDb_Dash_{Guid.NewGuid():N}"[..22];
            string? connStr = null;
            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, out connStr);
                var client = factory.CreateClient();

                // 1. Không có JWT -> 401
                var unauthResp = await client.GetAsync("/api/dashboard/summary");
                Assert.Equal(HttpStatusCode.Unauthorized, unauthResp.StatusCode);

                // 2. Đăng nhập lấy token Admin
                var loginResp = await client.PostAsJsonAsync("/api/Auth/Login", new
                {
                    email = "dash-admin@kho.test",
                    password = "DashAdmin@2026!"
                });
                loginResp.EnsureSuccessStatusCode();
                var loginDoc = JsonDocument.Parse(await loginResp.Content.ReadAsStringAsync());
                var token = loginDoc.RootElement.GetProperty("token").GetString()!;

                // 3. Seed dữ liệu nhanh trực tiếp vào DB test
                using (var scope = factory.Services.CreateScope())
                {
                    var dbCtx = scope.ServiceProvider.GetRequiredService<KhoBackend.Data.AppDbContext>();
                    var cat = new Category { Name = "Kho Điện" };
                    var cust = new Customer { Name = "Anh Minh", Phone = "0905111222" };
                    dbCtx.Categories.Add(cat);
                    dbCtx.Customers.Add(cust);
                    await dbCtx.SaveChangesAsync();

                    dbCtx.Products.Add(new Product
                    {
                        Sku = "HTTP-01",
                        Name = "Đèn LED",
                        CategoryId = cat.Id,
                        Price = 250000m,
                        CostPrice = 150000m,
                        StockQuantity = 3,
                        MinStockLevel = 5
                    });
                    dbCtx.Orders.Add(new Order
                    {
                        CustomerId = cust.Id,
                        Status = "COMPLETED",
                        TotalAmount = 750000m,
                        PaidAmount = 750000m,
                        OrderDate = DateTime.UtcNow
                    });
                    await dbCtx.SaveChangesAsync();
                }

                var req = new HttpRequestMessage(HttpMethod.Get, "/api/dashboard/summary");
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                var resp = await client.SendAsync(req);
                Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

                var dto = await resp.Content.ReadFromJsonAsync<DashboardSummaryDto>(new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
                Assert.NotNull(dto);
                Assert.Equal(1, dto!.TotalProducts);
                Assert.Equal(1, dto.LowStockCount);
                Assert.Equal(750000m, dto.TotalRevenue);
                Assert.Single(dto.RecentOrders);
                Assert.Equal(7, dto.RevenueChartPoints.Count);
            }
            finally
            {
                if (!string.IsNullOrWhiteSpace(connStr))
                {
                    await CleanupDbAsync(connStr);
                }
            }
        }

        [Fact]
        public async Task OrderReturns_AreDeductedConsistently_InOrderPaged_Dashboard_AndReport()
        {
            var dbName = $"KhoDb_RetRpt_{Guid.NewGuid():N}"[..23];
            string? connStr = null;

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                connStr = SqlServerTestDb.BuildTestConnectionString(dbName);
                var opts = new DbContextOptionsBuilder<KhoBackend.Data.AppDbContext>()
                    .UseSqlServer(connStr)
                    .Options;

                await using var db = new KhoBackend.Data.AppDbContext(opts);
                await db.Database.MigrateAsync();

                var cat = new Category { Name = "CatRet" };
                var cust = new Customer { Name = "Khách Return", Phone = "0908889991" };
                db.Categories.Add(cat);
                db.Customers.Add(cust);
                await db.SaveChangesAsync();

                var prodA = new Product { Sku = "RR-A", Name = "SP A", CategoryId = cat.Id, Price = 100000m, CostPrice = 60000m, StockQuantity = 10, MinStockLevel = 1 };
                var prodB = new Product { Sku = "RR-B", Name = "SP B", CategoryId = cat.Id, Price = 50000m, CostPrice = 30000m, StockQuantity = 10, MinStockLevel = 1 };
                db.Products.AddRange(prodA, prodB);
                await db.SaveChangesAsync();

                // Order: 2x A (200k, cost 120k) + 1x B (50k, cost 30k) = 250k gross, paid 100k
                var now = DateTime.UtcNow;
                var order = new Order
                {
                    CustomerId = cust.Id,
                    OrderDate = now,
                    Status = "COMPLETED",
                    TotalAmount = 250000m,
                    PaidAmount = 100000m,
                    OrderItems = new List<OrderItem>
                    {
                        new() { ProductId = prodA.Id, Quantity = 2, Price = 100000m, CostPrice = 60000m },
                        new() { ProductId = prodB.Id, Quantity = 1, Price = 50000m, CostPrice = 30000m }
                    }
                };
                db.Orders.Add(order);
                await db.SaveChangesAsync();

                // Return 1x A (restock=true, 100k) + 1x B (restock=false damaged, 50k) = 150k returned
                // Expected Net Revenue = 250k - 150k = 100k
                // Expected Debt = 100k - 100k = 0 (NOT a DEBT order!)
                // Expected COGS = (120k + 30k) - 60k (restocked A only; damaged B stays in COGS) = 90k
                // Expected Gross Profit = 100k - 90k = 10k
                // Expected TopSelling = ONLY A with TotalSold = 1, TotalRevenue = 100k (B net sold = 0)
                db.OrderReturns.Add(new OrderReturn
                {
                    ReturnCode = "RET-TEST-01",
                    OrderId = order.Id,
                    Reason = "A lành, B hỏng",
                    TotalRefundAmount = 150000m,
                    RefundedCashAmount = 0m,
                    ProcessedByUsername = "admin",
                    CreatedAt = now,
                    Items = new List<OrderReturnItem>
                    {
                        new() { ProductId = prodA.Id, Quantity = 1, UnitPrice = 100000m, RestockToInventory = true },
                        new() { ProductId = prodB.Id, Quantity = 1, UnitPrice = 50000m, RestockToInventory = false }
                    }
                });
                await db.SaveChangesAsync();

                var dash = await new DashboardService(db).GetSummaryAsync();
                Assert.Equal(100000m, dash.TotalRevenue);
                Assert.Equal(100000m, dash.CompletedRevenue);
                Assert.Equal(0m, dash.TotalCustomerDebt);
                Assert.Equal(0, dash.DebtOrdersCount);
                Assert.Equal(90000m, dash.TotalCostOfGoodsSold);
                Assert.Equal(10000m, dash.GrossProfit);
                Assert.Single(dash.TopSellingProducts);
                Assert.Equal(prodA.Id, dash.TopSellingProducts[0].ProductId);
                Assert.Equal(1, dash.TopSellingProducts[0].TotalSold);
                Assert.Equal(100000m, dash.TopSellingProducts[0].TotalRevenue);
                Assert.Equal(100000m, dash.RevenueChartPoints.Sum(p => p.Revenue));

                var report = await new ReportService(db).GetOverviewReportAsync();
                Assert.Equal(100000m, report.TotalRevenue);
                Assert.Equal(0m, report.TotalCustomerDebt);
                Assert.Equal(0, report.DebtOrdersCount);
                Assert.Equal(90000m, report.TotalCostOfGoodsSold);
                Assert.Equal(10000m, report.GrossProfit);
                Assert.Single(report.TopSellingProducts);
                Assert.Equal(1, report.TopSellingProducts[0].TotalSold);
                Assert.Equal(100000m, report.DailyRevenueLast7Days.Sum(p => p.Revenue));

                var orderSvc = new OrderService(db, new AuditLogService(db));
                var debtPaged = await orderSvc.GetOrdersPagedAsync(new KhoBackend.DTOs.Orders.OrderPagedQueryDto
                {
                    Status = "DEBT",
                    Page = 1,
                    PageSize = 20
                });
                Assert.Equal(0, debtPaged.TotalCount);

                var allPaged = await orderSvc.GetOrdersPagedAsync(new KhoBackend.DTOs.Orders.OrderPagedQueryDto
                {
                    Status = "ALL",
                    Page = 1,
                    PageSize = 20
                });
                Assert.Equal(100000m, allPaged.Summary!.TotalRevenue);
                Assert.Equal(0m, allPaged.Summary.TotalDebtAmount);
            }
            finally
            {
                if (!string.IsNullOrWhiteSpace(connStr))
                {
                    await CleanupDbAsync(connStr);
                }
            }
        }
    }
}
