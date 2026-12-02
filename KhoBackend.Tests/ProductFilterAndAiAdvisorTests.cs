using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using KhoBackend.Data;
using KhoBackend.DTOs.Catalog;
using KhoBackend.DTOs.Chat;
using KhoBackend.Models;
using KhoBackend.Services.Implementations;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace KhoBackend.Tests
{
    [Collection("EnvDependentTests")]
    public class ProductFilterAndAiAdvisorTests
    {
        private static WebApplicationFactory<Program> CreateFactory(string dbName, out string connStr)
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("JWT_SECRET_KEY")))
            {
                Environment.SetEnvironmentVariable("JWT_SECRET_KEY", "TestSecretKeyForUnitTestingWhichIsAtLeast32CharsLong!");
            }
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_USER", "adv-admin@kho.test");
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_PASSWORD", "AdvAdmin@2026!");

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
        public async Task ProductService_CustomDaysDateRangeAndSort_FiltersAccuratelyOnSqlServer()
        {
            var db = new SqlServerTestDb();
            await db.InitializeAsync();
            try
            {
                var cat = new Category { Name = "Thực phẩm & Đồ uống" };
                db.Context.Categories.Add(cat);
                await db.Context.SaveChangesAsync();

                var todayUtc = DateTime.UtcNow.Date;
                db.Context.Products.AddRange(
                    new Product
                    {
                        Sku = "EXP-05",
                        Name = "Sữa tươi 5 ngày",
                        CategoryId = cat.Id,
                        Price = 30000m,
                        CostPrice = 20000m,
                        StockQuantity = 10,
                        MinStockLevel = 5,
                        ExpiryDate = todayUtc.AddDays(5),
                        CreatedAt = todayUtc.AddDays(-10)
                    },
                    new Product
                    {
                        Sku = "EXP-25",
                        Name = "Bánh quy 25 ngày",
                        CategoryId = cat.Id,
                        Price = 50000m,
                        CostPrice = 35000m,
                        StockQuantity = 2,
                        MinStockLevel = 5,
                        ExpiryDate = todayUtc.AddDays(25),
                        CreatedAt = todayUtc.AddDays(-20)
                    },
                    new Product
                    {
                        Sku = "EXP-PAST",
                        Name = "Nước ép quá hạn",
                        CategoryId = cat.Id,
                        Price = 25000m,
                        CostPrice = 15000m,
                        StockQuantity = 4,
                        MinStockLevel = 2,
                        ExpiryDate = todayUtc.AddDays(-3),
                        CreatedAt = todayUtc.AddDays(-40)
                    },
                    new Product
                    {
                        Sku = "AGE-150",
                        Name = "Gia dụng tồn 150 ngày",
                        CategoryId = cat.Id,
                        Price = 200000m,
                        CostPrice = 120000m,
                        StockQuantity = 8,
                        MinStockLevel = 2,
                        ExpiryDate = null,
                        CreatedAt = todayUtc.AddDays(-150)
                    }
                );
                await db.Context.SaveChangesAsync();

                var service = new ProductService(db.Context, new AuditLogService(db.Context));

                // 1. Backward compatible GetAllAsync()
                var all = await service.GetAllAsync();
                Assert.Equal(4, all.Count);

                // 2. ExpiryWithinDays = 10 -> only EXP-05
                var within10 = await service.GetAllAsync(new ProductFilterQueryDto { ExpiryWithinDays = 10 });
                Assert.Single(within10);
                Assert.Equal("EXP-05", within10[0].Sku);

                // 3. StockAgeOverDays = 120 -> only AGE-150
                var ageOver120 = await service.GetAllAsync(new ProductFilterQueryDto { StockAgeOverDays = 120 });
                Assert.Single(ageOver120);
                Assert.Equal("AGE-150", ageOver120[0].Sku);

                // 4. Date range ExpiryFrom..ExpiryTo -> EXP-05 and EXP-25
                var rangeExp = await service.GetAllAsync(new ProductFilterQueryDto
                {
                    ExpiryFrom = todayUtc,
                    ExpiryTo = todayUtc.AddDays(30),
                    SortBy = "fefo_asc"
                });
                Assert.Equal(2, rangeExp.Count);
                Assert.Equal("EXP-05", rangeExp[0].Sku);
                Assert.Equal("EXP-25", rangeExp[1].Sku);

                // 5. StockStatus = low_stock -> EXP-25 (2 <= 5)
                var lowStock = await service.GetAllAsync(new ProductFilterQueryDto { StockStatus = "low_stock" });
                Assert.Single(lowStock);
                Assert.Equal("EXP-25", lowStock[0].Sku);

                // 6. StockStatus = expired -> EXP-PAST
                var expired = await service.GetAllAsync(new ProductFilterQueryDto { StockStatus = "expired" });
                Assert.Single(expired);
                Assert.Equal("EXP-PAST", expired[0].Sku);

                // 7. SortBy = stock_value_desc -> AGE-150 (120000 * 8 = 960000) first
                var byValue = await service.GetAllAsync(new ProductFilterQueryDto { SortBy = "stock_value_desc" });
                Assert.Equal("AGE-150", byValue[0].Sku);
            }
            finally
            {
                await db.DisposeAsync();
            }
        }

        [Fact]
        public async Task ProductAdvisorEndpoint_RequiresAuth_AndComputesDecimalSummaryAndAdvice()
        {
            var dbName = $"KhoDb_Adv_{Guid.NewGuid():N}"[..22];
            using var factory = CreateFactory(dbName, out var connStr);
            try
            {
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

                // 1. Unauthenticated -> 401
                var unauthResp = await client.PostAsJsonAsync("/api/chat/product-advisor", new ProductAiAdvisorRequestDto
                {
                    ProductIds = new List<int> { 1 },
                    TaskType = "business_clearance"
                });
                Assert.Equal(HttpStatusCode.Unauthorized, unauthResp.StatusCode);

                // 2. Login as Bootstrap Admin
                var loginResp = await client.PostAsJsonAsync("/api/Auth/Login", new
                {
                    email = "adv-admin@kho.test",
                    password = "AdvAdmin@2026!"
                });
                Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
                var token = (await loginResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

                // 3. Seed category + products directly in SQL Server
                int p1Id, p2Id;
                var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connStr).Options;
                await using (var ctx = new AppDbContext(opts))
                {
                    var cat = new Category { Name = "Đồ uống" };
                    ctx.Categories.Add(cat);
                    await ctx.SaveChangesAsync();

                    var p1 = new Product
                    {
                        Sku = "ADV-01",
                        Name = "Trà xanh đóng chai",
                        CategoryId = cat.Id,
                        Price = 15000.50m,
                        CostPrice = 10000.25m,
                        StockQuantity = 10,
                        MinStockLevel = 3,
                        ExpiryDate = DateTime.UtcNow.Date.AddDays(7)
                    };
                    var p2 = new Product
                    {
                        Sku = "ADV-02",
                        Name = "Cà phê lon",
                        CategoryId = cat.Id,
                        Price = 20000m,
                        CostPrice = 12000m,
                        StockQuantity = 5,
                        MinStockLevel = 2,
                        ExpiryDate = DateTime.UtcNow.Date.AddDays(20)
                    };
                    ctx.Products.AddRange(p1, p2);
                    await ctx.SaveChangesAsync();
                    p1Id = p1.Id;
                    p2Id = p2.Id;
                }

                // 4. Call POST /api/chat/product-advisor
                var advResp = await client.PostAsJsonAsync("/api/chat/product-advisor", new ProductAiAdvisorRequestDto
                {
                    ProductIds = new List<int> { p1Id, p2Id },
                    TaskType = "combo_bundling",
                    FilterContextSummary = "Sắp hết hạn <= 20 ngày",
                    CustomPrompt = "Ưu tiên đẩy hàng nhanh cuối tuần"
                });

                var body = await advResp.Content.ReadAsStringAsync();
                Assert.True(advResp.StatusCode == HttpStatusCode.OK, $"Expected 200 OK, got {advResp.StatusCode}: {body}");

                var result = JsonSerializer.Deserialize<ProductAiAdvisorResponseDto>(body, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
                Assert.NotNull(result);
                Assert.Equal(2, result!.Summary.TotalMatchedProducts);
                Assert.Equal(15, result.Summary.TotalStockUnits);
                // 10 * 10000.25 + 5 * 12000 = 100002.50 + 60000 = 160002.50
                Assert.Equal(160002.50m, result.Summary.TotalCostValue);
                // 10 * 15000.50 + 5 * 20000 = 150005.00 + 100000 = 250005.00
                Assert.Equal(250005.00m, result.Summary.TotalRetailValue);
                Assert.False(string.IsNullOrWhiteSpace(result.Advice));
            }
            finally
            {
                await CleanupDbAsync(connStr);
            }
        }
    }
}
