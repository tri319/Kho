using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using KhoBackend.Data;
using KhoBackend.DTOs.Chat;
using KhoBackend.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace KhoBackend.Tests
{
    [Collection("EnvDependentTests")]
    public class AiCopilotAllModulesTests
    {
        private static WebApplicationFactory<Program> CreateFactory(string dbName, out string connStr)
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("JWT_SECRET_KEY")))
            {
                Environment.SetEnvironmentVariable("JWT_SECRET_KEY", "TestSecretKeyForUnitTestingWhichIsAtLeast32CharsLong!");
            }
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_USER", "copilot-admin@kho.test");
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_PASSWORD", "CopilotAdmin@2026!");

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
        public async Task AllNineCopilotModules_AndOperationalEndpoints_RespectRbacAndDecimalSqlServer()
        {
            var dbName = $"KhoDb_Cop_{Guid.NewGuid():N}"[..22];
            using var factory = CreateFactory(dbName, out var connStr);
            try
            {
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

                // 1. Unauthenticated access -> 401 Unauthorized
                var unauthCopilot = await client.PostAsJsonAsync("/api/chat/copilot", new ModuleCopilotRequestDto
                {
                    Module = "dashboard",
                    TaskType = "daily_briefing"
                });
                Assert.Equal(HttpStatusCode.Unauthorized, unauthCopilot.StatusCode);

                // 2. Seed real SQL Server entities
                int catId, prod1Id, prod2Id, expiredId, custId, supId;
                var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connStr).Options;
                await using (var ctx = new AppDbContext(opts))
                {
                    var cat = new Category { Name = "Thực phẩm & Đồ uống", Description = "Hàng tiêu dùng nhanh" };
                    var cust = new Customer { Name = "Nguyễn Minh VIP", Phone = "0905551234", TotalPurchased = 12500000m };
                    var sup = new Supplier { Name = "NCC An Thịnh", Phone = "0907778888" };
                    ctx.Categories.Add(cat);
                    ctx.Customers.Add(cust);
                    ctx.Suppliers.Add(sup);
                    await ctx.SaveChangesAsync();

                    catId = cat.Id;
                    custId = cust.Id;
                    supId = sup.Id;

                    var p1 = new Product
                    {
                        Sku = "FOOD-TRA-01",
                        Name = "Trà Ô Long Không Đường",
                        CategoryId = catId,
                        Price = 20000m,
                        CostPrice = 12500.50m,
                        StockQuantity = 3,
                        MinStockLevel = 10,
                        ExpiryDate = DateTime.UtcNow.Date.AddDays(10)
                    };
                    var p2 = new Product
                    {
                        Sku = "FOOD-SUA-02",
                        Name = "Sữa Hạt Óc Chó",
                        CategoryId = catId,
                        Price = 35000m,
                        CostPrice = 22000m,
                        StockQuantity = 40,
                        MinStockLevel = 5,
                        ExpiryDate = DateTime.UtcNow.Date.AddDays(60)
                    };
                    var pExp = new Product
                    {
                        Sku = "FOOD-EXP-99",
                        Name = "Bánh hết hạn",
                        CategoryId = catId,
                        Price = 15000m,
                        CostPrice = 9000m,
                        StockQuantity = 10,
                        MinStockLevel = 2,
                        ExpiryDate = DateTime.UtcNow.Date.AddDays(-2)
                    };
                    ctx.Products.AddRange(p1, p2, pExp);
                    await ctx.SaveChangesAsync();

                    prod1Id = p1.Id;
                    prod2Id = p2.Id;
                    expiredId = pExp.Id;

                    var order = new Order
                    {
                        CustomerId = custId,
                        Status = "COMPLETED",
                        OrderDate = DateTime.UtcNow.AddDays(-1),
                        TotalAmount = 55000m,
                        PaidAmount = 55000m,
                        OrderItems = new List<OrderItem>
                        {
                            new() { ProductId = prod1Id, Quantity = 1, Price = 20000m, CostPrice = 12500.50m },
                            new() { ProductId = prod2Id, Quantity = 1, Price = 35000m, CostPrice = 22000m }
                        }
                    };
                    ctx.Orders.Add(order);

                    var voucher = new InventoryVoucher
                    {
                        VoucherNumber = "0000001",
                        Type = "IN",
                        VoucherDate = DateTime.UtcNow.AddDays(-2),
                        SupplierId = supId,
                        PartnerName = sup.Name,
                        TotalQuantity = 40,
                        TotalAmount = 880000m,
                        Items = new List<InventoryTransaction>
                        {
                            new() { ProductId = prod2Id, Type = "IN", Quantity = 40, UnitPrice = 22000m, LineTotal = 880000m, SupplierId = supId }
                        }
                    };
                    ctx.InventoryVouchers.Add(voucher);
                    await ctx.SaveChangesAsync();
                }

                // 3. Login as Bootstrap Admin
                var adminLogin = await client.PostAsJsonAsync("/api/Auth/Login", new
                {
                    email = "copilot-admin@kho.test",
                    password = "CopilotAdmin@2026!"
                });
                Assert.Equal(HttpStatusCode.OK, adminLogin.StatusCode);
                var adminToken = (await adminLogin.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

                // 4. Test all 9 modules on POST /api/chat/copilot
                var modules = new (string Module, string Task)[]
                {
                    ("dashboard", "daily_briefing"),
                    ("products", "overview"),
                    ("categories", "portfolio_balance"),
                    ("inventory", "restock_forecast"),
                    ("orders", "fulfillment_priority"),
                    ("customers", "rfm_segmentation"),
                    ("suppliers", "supplier_scorecard"),
                    ("reports", "chart_narrative"),
                    ("security_audit", "anomaly_scan")
                };

                foreach (var (module, task) in modules)
                {
                    var resp = await client.PostAsJsonAsync("/api/chat/copilot", new ModuleCopilotRequestDto
                    {
                        Module = module,
                        TaskType = task,
                        DateFrom = DateTime.UtcNow.Date.AddDays(-30),
                        DateTo = DateTime.UtcNow.Date
                    });
                    var body = await resp.Content.ReadAsStringAsync();
                    Assert.True(resp.StatusCode == HttpStatusCode.OK, $"Module '{module}' failed ({resp.StatusCode}): {body}");
                    var dto = JsonSerializer.Deserialize<ModuleCopilotResponseDto>(body, new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });
                    Assert.NotNull(dto);
                    Assert.False(dto!.UsedLiveAi);
                    Assert.False(string.IsNullOrWhiteSpace(dto.AnalysisMarkdown));
                    Assert.False(string.IsNullOrWhiteSpace(dto.ContextMetricsSummary));
                }

                // 5. Verify Reports & AuditLogs date-filtered GET endpoints remain backward-compatible
                var repResp = await client.GetAsync($"/api/Reports/Overview?fromDate={DateTime.UtcNow.AddDays(-7):yyyy-MM-dd}&toDate={DateTime.UtcNow:yyyy-MM-dd}");
                Assert.Equal(HttpStatusCode.OK, repResp.StatusCode);
                var auditResp = await client.GetAsync($"/api/AuditLogs?limit=20&fromDate={DateTime.UtcNow.AddDays(-7):yyyy-MM-dd}&toDate={DateTime.UtcNow:yyyy-MM-dd}");
                Assert.Equal(HttpStatusCode.OK, auditResp.StatusCode);

                // 6. Test AutoFill SKU uniqueness & Category matching
                var autoResp = await client.PostAsJsonAsync("/api/chat/autofill-product", new ProductAutoFillRequestDto
                {
                    ProductName = "Trà Ô Long Không Đường",
                    ImportPrice = 12000m
                });
                Assert.Equal(HttpStatusCode.OK, autoResp.StatusCode);
                var autoDto = await autoResp.Content.ReadFromJsonAsync<ProductAutoFillResponseDto>();
                Assert.NotNull(autoDto);
                Assert.NotEqual("FOOD-TRA-01", autoDto!.SuggestedSku);
                Assert.Equal(catId, autoDto.SuggestedCategoryId);

                // 7. Test Restock Draft & Order Upsell
                var restockResp = await client.PostAsJsonAsync("/api/chat/suggest-restock-draft", new RestockDraftRequestDto { TargetDays = 14 });
                Assert.Equal(HttpStatusCode.OK, restockResp.StatusCode);
                var restockDto = await restockResp.Content.ReadFromJsonAsync<RestockDraftSuggestionResponseDto>();
                Assert.NotNull(restockDto);
                Assert.Contains(restockDto!.Items, x => x.ProductId == prod1Id && x.SuggestedQuantity > 0);

                var upsellResp = await client.PostAsJsonAsync("/api/chat/suggest-order-upsell", new OrderUpsellRequestDto
                {
                    CustomerId = custId,
                    CartProductIds = new List<int> { prod1Id }
                });
                Assert.Equal(HttpStatusCode.OK, upsellResp.StatusCode);
                var upsellDto = await upsellResp.Content.ReadFromJsonAsync<OrderUpsellResponseDto>();
                Assert.NotNull(upsellDto);
                Assert.Contains(upsellDto!.Suggestions, s => s.ProductId == prod2Id);
                Assert.DoesNotContain(upsellDto.Suggestions, s => s.ProductId == expiredId || s.ProductId == prod1Id);

                // 8. RBAC check: Employee role cannot access security_audit -> 403 Forbidden
                var createEmp = await client.PostAsJsonAsync("/api/Users", new
                {
                    name = "Nhân viên Copilot",
                    email = "emp-cop@kho.test",
                    password = "EmpCopilot@2026!",
                    role = "Employee"
                });
                Assert.Equal(HttpStatusCode.OK, createEmp.StatusCode);

                var empLogin = await client.PostAsJsonAsync("/api/Auth/Login", new
                {
                    email = "emp-cop@kho.test",
                    password = "EmpCopilot@2026!"
                });
                Assert.Equal(HttpStatusCode.OK, empLogin.StatusCode);
                var empToken = (await empLogin.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;

                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", empToken);
                var forbiddenResp = await client.PostAsJsonAsync("/api/chat/copilot", new ModuleCopilotRequestDto
                {
                    Module = "security_audit",
                    TaskType = "anomaly_scan"
                });
                Assert.Equal(HttpStatusCode.Forbidden, forbiddenResp.StatusCode);
            }
            finally
            {
                await CleanupDbAsync(connStr);
            }
        }
    }
}
