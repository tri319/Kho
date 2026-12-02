using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using KhoBackend.Data;
using KhoBackend.DTOs.Catalog;
using KhoBackend.DTOs.Common;
using KhoBackend.DTOs.Inventory;
using KhoBackend.DTOs.Orders;
using KhoBackend.DTOs.Partners;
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
    public class ServerSidePaginationTests
    {
        private static WebApplicationFactory<Program> CreateFactory(string dbName, out string connStr)
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("JWT_SECRET_KEY")))
            {
                Environment.SetEnvironmentVariable("JWT_SECRET_KEY", "TestSecretKeyForUnitTestingWhichIsAtLeast32CharsLong!");
            }
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_USER", "page-admin@kho.test");
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_PASSWORD", "PageAdmin@2026!");

            var baseConn = Environment.GetEnvironmentVariable("KHO_TEST_SQLSERVER")
                ?? "Server=KKKK\\SQLEXPRESS;Database=KhoAppDB;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;MultipleActiveResultSets=true;";
            var builder = new SqlConnectionStringBuilder(baseConn)
            {
                InitialCatalog = dbName,
                TrustServerCertificate = true,
                MultipleActiveResultSets = true
            };
            connStr = builder.ConnectionString;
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
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connStr).Options;
            await using var ctx = new AppDbContext(opts);
            await ctx.Database.EnsureDeletedAsync();
        }

        [Fact]
        public async Task ProductService_GetPagedAsync_Paginates45ItemsDeterministically_AndClampsPageSize()
        {
            var db = new SqlServerTestDb();
            await db.InitializeAsync();
            try
            {
                var catA = new Category { Name = "Đồ uống" };
                var catB = new Category { Name = "Bánh kẹo" };
                db.Context.Categories.AddRange(catA, catB);
                await db.Context.SaveChangesAsync();

                var todayUtc = DateTime.UtcNow.Date;
                decimal expectedAllValue = 0m;
                int expectedAllUnits = 0;

                for (int i = 1; i <= 45; i++)
                {
                    var isCatA = i <= 30;
                    var stock = (i % 5 == 0) ? 2 : 10 + (i % 4);
                    var minStock = 5;
                    var cost = 12345.50m + i * 10m;
                    var price = 20000.25m + i * 15m;
                    expectedAllUnits += stock;
                    expectedAllValue += cost * stock;

                    db.Context.Products.Add(new Product
                    {
                        Sku = $"PG-{(isCatA ? "DRK" : "SNK")}-{i:D3}",
                        Name = isCatA ? $"Cà phê Rang Xay Số {i:D2}" : $"Bánh Quy Bơ Số {i:D2}",
                        CategoryId = isCatA ? catA.Id : catB.Id,
                        Price = price,
                        CostPrice = cost,
                        StockQuantity = stock,
                        MinStockLevel = minStock,
                        ExpiryDate = i <= 5 ? todayUtc.AddDays(7) : null,
                        CreatedAt = todayUtc.AddDays(-(i * 3))
                    });
                }
                await db.Context.SaveChangesAsync();

                var auditService = new AuditLogService(db.Context);
                var productService = new ProductService(db.Context, auditService);

                var p1 = await productService.GetPagedAsync(new ProductPagedQueryDto { Page = 1, PageSize = 20 });
                var p2 = await productService.GetPagedAsync(new ProductPagedQueryDto { Page = 2, PageSize = 20 });
                var p3 = await productService.GetPagedAsync(new ProductPagedQueryDto { Page = 3, PageSize = 20 });

                Assert.Equal(45, p1.TotalCount);
                Assert.Equal(3, p1.TotalPages);
                Assert.False(p1.HasPreviousPage);
                Assert.True(p1.HasNextPage);
                Assert.Equal(20, p1.Items.Count);

                Assert.True(p2.HasPreviousPage);
                Assert.True(p2.HasNextPage);
                Assert.Equal(20, p2.Items.Count);

                Assert.True(p3.HasPreviousPage);
                Assert.False(p3.HasNextPage);
                Assert.Equal(5, p3.Items.Count);

                Assert.Equal(expectedAllUnits, p1.Summary!.TotalStockUnits);
                Assert.Equal(expectedAllValue, p1.Summary!.TotalStockValue);

                var allIds = p1.Items.Concat(p2.Items).Concat(p3.Items).Select(x => x.Id).ToList();
                Assert.Equal(45, allIds.Distinct().Count());

                // Server search + category filter across pages
                var filtered = await productService.GetPagedAsync(new ProductPagedQueryDto
                {
                    Page = 1,
                    PageSize = 20,
                    Search = "Cà phê",
                    CategoryId = catA.Id
                });
                Assert.Equal(30, filtered.TotalCount);
                Assert.Equal(20, filtered.Items.Count);

                // PageSize clamp [1..100]
                var clamped = await productService.GetPagedAsync(new ProductPagedQueryDto
                {
                    Page = 1,
                    PageSize = 5000
                });
                Assert.Equal(100, clamped.PageSize);
                Assert.Equal(45, clamped.Items.Count);
            }
            finally
            {
                await db.DisposeAsync();
            }
        }

        [Fact]
        public async Task OrderService_GetOrdersPagedAsync_Paginates35Orders_AndComputesDecimalSummary()
        {
            var db = new SqlServerTestDb();
            await db.InitializeAsync();
            try
            {
                var cat = new Category { Name = "Tạp hóa" };
                var custAlpha = new Customer { Name = "Công ty Alpha", Phone = "0900111222" };
                var custBeta = new Customer { Name = "Cửa hàng Beta", Phone = "0900333444" };
                db.Context.Categories.Add(cat);
                db.Context.Customers.AddRange(custAlpha, custBeta);
                await db.Context.SaveChangesAsync();

                var prod = new Product
                {
                    Sku = "ORD-SKU-1",
                    Name = "Hàng Test Đơn",
                    CategoryId = cat.Id,
                    Price = 100.50m,
                    CostPrice = 70.00m,
                    StockQuantity = 500,
                    MinStockLevel = 10
                };
                db.Context.Products.Add(prod);
                await db.Context.SaveChangesAsync();

                var baseDate = new DateTime(2026, 11, 1, 10, 0, 0, DateTimeKind.Utc);
                decimal expectedDebt = 0m;
                decimal expectedRevenue = 0m;
                int expectedPending = 0;

                for (int i = 1; i <= 35; i++)
                {
                    var isAlpha = i % 2 == 1;
                    var status = i <= 10 ? "PENDING" : (i <= 30 ? "COMPLETED" : "CANCELLED");
                    var total = 1000.25m * i;
                    var paid = status == "COMPLETED" ? total : (status == "PENDING" ? 200.00m : 0m);

                    if (status != "CANCELLED")
                    {
                        expectedRevenue += total;
                        if (total - paid > 0.01m)
                        {
                            expectedDebt += (total - paid);
                        }
                        if (status == "PENDING") expectedPending++;
                    }

                    var order = new Order
                    {
                        CustomerId = isAlpha ? custAlpha.Id : custBeta.Id,
                        OrderDate = baseDate.AddDays(i),
                        Status = status,
                        TotalAmount = total,
                        PaidAmount = paid,
                        ShippingAddress = $"Số {i} Đường Test",
                        CreatedByName = "Tester"
                    };
                    order.OrderItems.Add(new OrderItem
                    {
                        ProductId = prod.Id,
                        Quantity = 1,
                        Price = total
                    });
                    db.Context.Orders.Add(order);
                }
                await db.Context.SaveChangesAsync();

                var orderService = new OrderService(db.Context, new AuditLogService(db.Context));

                var page1 = await orderService.GetOrdersPagedAsync(new OrderPagedQueryDto { Page = 1, PageSize = 20 });
                var page2 = await orderService.GetOrdersPagedAsync(new OrderPagedQueryDto { Page = 2, PageSize = 20 });

                Assert.Equal(35, page1.TotalCount);
                Assert.Equal(2, page1.TotalPages);
                Assert.Equal(20, page1.Items.Count);
                Assert.Equal(15, page2.Items.Count);
                Assert.Equal(35, page1.Items.Concat(page2.Items).Select(o => o.Id).Distinct().Count());
                Assert.Equal(expectedRevenue, page1.Summary!.TotalRevenue);
                Assert.Equal(expectedDebt, page1.Summary!.TotalDebtAmount);
                Assert.Equal(expectedPending, page1.Summary!.PendingCount);

                // Filter Status=DEBT and search
                var debtPage = await orderService.GetOrdersPagedAsync(new OrderPagedQueryDto
                {
                    Page = 1,
                    PageSize = 20,
                    Status = "DEBT",
                    Search = "Alpha"
                });
                Assert.True(debtPage.TotalCount > 0);
                Assert.All(debtPage.Items, o =>
                {
                    Assert.NotEqual("CANCELLED", o.Status);
                    Assert.Equal("Công ty Alpha", o.Customer?.Name);
                    Assert.True(o.TotalAmount - o.PaidAmount > 0.01m);
                });

                // Date filter
                var dateFiltered = await orderService.GetOrdersPagedAsync(new OrderPagedQueryDto
                {
                    Page = 1,
                    PageSize = 20,
                    FromDate = baseDate.AddDays(1),
                    ToDate = baseDate.AddDays(5)
                });
                Assert.Equal(5, dateFiltered.TotalCount);
            }
            finally
            {
                await db.DisposeAsync();
            }
        }

        [Fact]
        public async Task PagedHttpEndpoints_WorkEndToEnd_PreserveLegacyEndpoints_AndEnforceAuditRbac()
        {
            var dbName = $"KhoDb_PagedHttp_{Guid.NewGuid():N}"[..24];
            using var factory = CreateFactory(dbName, out var connStr);
            try
            {
                using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

                var loginResp = await client.PostAsJsonAsync("/api/Auth/Login", new
                {
                    email = "page-admin@kho.test",
                    password = "PageAdmin@2026!"
                });
                Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
                var token = (await loginResp.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("token").GetString()!;
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

                // Seed via DbContext inside scope
                using (var scope = factory.Services.CreateScope())
                {
                    var ctx = scope.ServiceProvider.GetService(typeof(AppDbContext)) as AppDbContext;
                    Assert.NotNull(ctx);

                    var cat = new Category { Name = "Gia vị" };
                    var cust = new Customer { Name = "Khách VIP Pagination", Phone = "0911222333", TotalPurchased = 8000000m };
                    var sup = new Supplier { Name = "NCC Tiêu Chuẩn", Phone = "02899998888" };
                    ctx!.Categories.Add(cat);
                    ctx.Customers.Add(cust);
                    ctx.Suppliers.Add(sup);
                    await ctx.SaveChangesAsync();

                    var prod = new Product
                    {
                        Sku = "GV-001",
                        Name = "Hạt nêm cao cấp",
                        CategoryId = cat.Id,
                        Price = 55000m,
                        CostPrice = 38000m,
                        StockQuantity = 25,
                        MinStockLevel = 5
                    };
                    ctx.Products.Add(prod);
                    await ctx.SaveChangesAsync();

                    ctx.Orders.Add(new Order
                    {
                        CustomerId = cust.Id,
                        OrderDate = DateTime.UtcNow,
                        Status = "COMPLETED",
                        TotalAmount = 55000m,
                        PaidAmount = 55000m,
                        CreatedByName = "Admin"
                    });

                    ctx.InventoryVouchers.Add(new InventoryVoucher
                    {
                        VoucherNumber = "PN-0001",
                        Type = "IN",
                        SupplierId = sup.Id,
                        WarehouseName = "Kho chính",
                        TotalQuantity = 25,
                        TotalAmount = 950000m,
                        VoucherDate = DateTime.UtcNow,
                        CreatedByName = "Admin",
                        Items = new List<InventoryTransaction>
                        {
                            new InventoryTransaction
                            {
                                ProductId = prod.Id,
                                SupplierId = sup.Id,
                                Type = "IN",
                                Quantity = 25,
                                UnitPrice = 38000m,
                                TransactionDate = DateTime.UtcNow
                            }
                        }
                    });

                    ctx.AuditLogs.Add(new AuditLog
                    {
                        ActorEmail = "page-admin@kho.test",
                        ActorName = "Page Admin",
                        Action = "CREATE_PRODUCT",
                        EntityType = "Product",
                        EntityId = prod.Id,
                        Details = "Seed pagination test log",
                        CreatedAt = DateTime.UtcNow
                    });
                    await ctx.SaveChangesAsync();
                }

                // 1. Legacy endpoint still returns JSON array
                var legacyProducts = await client.GetFromJsonAsync<List<ProductDto>>("/api/Products");
                Assert.NotNull(legacyProducts);
                Assert.Single(legacyProducts!);

                // 2. Paged endpoint clamps PageSize=5000 -> 100
                var prodPaged = await client.GetFromJsonAsync<PagedResultDto<ProductDto>>("/api/Products/paged?page=1&pageSize=5000");
                Assert.NotNull(prodPaged);
                Assert.Equal(100, prodPaged!.PageSize);
                Assert.Equal(1, prodPaged.TotalCount);

                // 3. Inventory Vouchers & Transactions paged
                var voucherPaged = await client.GetFromJsonAsync<PagedResultDto<InventoryVoucherDto>>("/api/InventoryVouchers/paged?page=1&pageSize=20&type=IN");
                Assert.NotNull(voucherPaged);
                Assert.Equal(1, voucherPaged!.TotalCount);
                Assert.Equal(950000m, voucherPaged.Summary!.TotalAmount);

                var txPaged = await client.GetFromJsonAsync<PagedResultDto<InventoryTransactionDto>>("/api/InventoryTransactions/paged?page=1&pageSize=20");
                Assert.NotNull(txPaged);
                Assert.Equal(1, txPaged!.TotalCount);

                // 4. Customers (vip & active_30d) & Suppliers paged
                var vipPaged = await client.GetFromJsonAsync<PagedResultDto<CustomerDto>>("/api/Customers/paged?segment=vip");
                Assert.NotNull(vipPaged);
                Assert.Equal(1, vipPaged!.TotalCount);

                var activePaged = await client.GetFromJsonAsync<PagedResultDto<CustomerDto>>("/api/Customers/paged?segment=active_30d");
                Assert.NotNull(activePaged);
                Assert.Equal(1, activePaged!.TotalCount);

                var supPaged = await client.GetFromJsonAsync<PagedResultDto<SupplierDto>>("/api/Suppliers/paged?search=Tiêu");
                Assert.NotNull(supPaged);
                Assert.Equal(1, supPaged!.TotalCount);

                // 5. AuditLogs paged for Admin = 200 OK
                var auditPaged = await client.GetFromJsonAsync<PagedResultDto<AuditLogDto>>("/api/AuditLogs/paged?page=1&pageSize=20");
                Assert.NotNull(auditPaged);
                Assert.True(auditPaged!.TotalCount >= 1);

                // 6. RBAC: Employee calling /api/AuditLogs/paged gets 403 Forbidden
                var empCreate = await client.PostAsJsonAsync("/api/Users", new
                {
                    name = "Employee Paged",
                    email = "emp-page@kho.test",
                    password = "EmpPassword123!",
                    role = "Employee"
                });
                Assert.Equal(HttpStatusCode.OK, empCreate.StatusCode);

                using var empClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var empLogin = await empClient.PostAsJsonAsync("/api/Auth/Login", new
                {
                    email = "emp-page@kho.test",
                    password = "EmpPassword123!"
                });
                Assert.Equal(HttpStatusCode.OK, empLogin.StatusCode);
                var empToken = (await empLogin.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("token").GetString()!;
                empClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", empToken);

                var forbiddenAudit = await empClient.GetAsync("/api/AuditLogs/paged");
                Assert.Equal(HttpStatusCode.Forbidden, forbiddenAudit.StatusCode);
            }
            finally
            {
                await CleanupDbAsync(connStr);
            }
        }
    }
}
