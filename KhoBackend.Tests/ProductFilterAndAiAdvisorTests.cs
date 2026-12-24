using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using KhoBackend.Data;
using KhoBackend.DTOs.Catalog;
using KhoBackend.DTOs.Chat;
using KhoBackend.DTOs.Common;
using KhoBackend.Models;
using KhoBackend.Services.Implementations;
using KhoBackend.Services.Implementations.Copilot;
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
        public async Task ProductService_CustomDaysDateRangeAndSort_FiltersAccuratelyOnSqlServer()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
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
            string? connStr = null;
            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, out connStr);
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

                // 5. Call POST /api/chat/copilot for dashboard & categories
                var dashResp = await client.PostAsJsonAsync("/api/chat/copilot", new ModuleCopilotRequestDto
                {
                    Module = "dashboard",
                    TaskType = "daily_briefing"
                });
                Assert.Equal(HttpStatusCode.OK, dashResp.StatusCode);
                var dashJson = await dashResp.Content.ReadFromJsonAsync<ModuleCopilotResponseDto>();
                Assert.NotNull(dashJson);
                Assert.False(string.IsNullOrWhiteSpace(dashJson!.AnalysisMarkdown));
                Assert.NotEmpty(dashJson.QuickActions);

                var catResp = await client.PostAsJsonAsync("/api/chat/copilot", new ModuleCopilotRequestDto
                {
                    Module = "categories",
                    TaskType = "portfolio_balance"
                });
                Assert.Equal(HttpStatusCode.OK, catResp.StatusCode);
                var catJson = await catResp.Content.ReadFromJsonAsync<ModuleCopilotResponseDto>();
                Assert.NotNull(catJson);
                Assert.Contains("danh mục", catJson!.ContextMetricsSummary);

                // 6. Call POST /api/chat/autofill-product
                var autoResp = await client.PostAsJsonAsync("/api/chat/autofill-product", new ProductAutoFillRequestDto
                {
                    ProductName = "Trà Ô Long Hạt Chia Không Đường 450ml",
                    ImportPrice = 10000m
                });
                Assert.Equal(HttpStatusCode.OK, autoResp.StatusCode);
                var autoJson = await autoResp.Content.ReadFromJsonAsync<ProductAutoFillResponseDto>();
                Assert.NotNull(autoJson);
                Assert.False(string.IsNullOrWhiteSpace(autoJson!.SuggestedSku));
                Assert.True(autoJson.SuggestedCategoryId > 0);
                Assert.True(autoJson.SuggestedPrice >= 12000m);
                Assert.NotNull(autoJson.SuggestedShelfLifeDays);

                // 7. RBAC: Employee calling security_audit gets 403 Forbidden
                var createEmp = await client.PostAsJsonAsync("/api/Users", new
                {
                    name = "NV Test",
                    email = "nv-adv@kho.test",
                    password = "NvPassword123",
                    role = "Employee"
                });
                Assert.Equal(HttpStatusCode.OK, createEmp.StatusCode);
                var empLogin = await client.PostAsJsonAsync("/api/Auth/Login", new
                {
                    email = "nv-adv@kho.test",
                    password = "NvPassword123"
                });
                Assert.Equal(HttpStatusCode.OK, empLogin.StatusCode);
                var empToken = (await empLogin.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", empToken);
                var auditForbidden = await client.PostAsJsonAsync("/api/chat/copilot", new ModuleCopilotRequestDto
                {
                    Module = "security_audit",
                    TaskType = "overview"
                });
                Assert.Equal(HttpStatusCode.Forbidden, auditForbidden.StatusCode);

                // 8. Test POST /api/chat/suggest-restock-draft and /api/chat/suggest-order-upsell
                // Seed 1 low-stock item and 1 expired item in SQL Server
                int lowStockId, expiredId;
                await using (var ctx2 = new AppDbContext(opts))
                {
                    var cat2 = await ctx2.Categories.FirstAsync();
                    var lowProd = new Product
                    {
                        Sku = "LOW-RST",
                        Name = "Sữa hạt sắp hết",
                        CategoryId = cat2.Id,
                        Price = 40000m,
                        CostPrice = 28000m,
                        StockQuantity = 1,
                        MinStockLevel = 10,
                        ExpiryDate = DateTime.UtcNow.Date.AddDays(40)
                    };
                    var expProd = new Product
                    {
                        Sku = "EXP-NOUPSELL",
                        Name = "Bánh hết hạn không upsell",
                        CategoryId = cat2.Id,
                        Price = 20000m,
                        CostPrice = 10000m,
                        StockQuantity = 20,
                        MinStockLevel = 2,
                        ExpiryDate = DateTime.UtcNow.Date.AddDays(-5)
                    };
                    ctx2.Products.AddRange(lowProd, expProd);
                    await ctx2.SaveChangesAsync();
                    lowStockId = lowProd.Id;
                    expiredId = expProd.Id;
                }

                var restockResp = await client.PostAsJsonAsync("/api/chat/suggest-restock-draft", new RestockDraftRequestDto
                {
                    TargetDays = 14,
                    MaxItems = 10
                });
                Assert.Equal(HttpStatusCode.OK, restockResp.StatusCode);
                var restockJson = await restockResp.Content.ReadFromJsonAsync<RestockDraftSuggestionResponseDto>();
                Assert.NotNull(restockJson);
                Assert.Contains(restockJson!.Items, i => i.ProductId == lowStockId && i.SuggestedQuantity > 0);
                // [P1-10]: Employee must not receive cost/purchase prices from restock draft or advisor/inventory Copilot.
                Assert.All(restockJson.Items, i => Assert.Equal(0m, i.SuggestedUnitPrice));

                var empAdvisorResp = await client.PostAsJsonAsync("/api/chat/product-advisor", new ProductAiAdvisorRequestDto
                {
                    ProductIds = new List<int> { lowStockId },
                    TaskType = "inventory_capital"
                });
                Assert.Equal(HttpStatusCode.OK, empAdvisorResp.StatusCode);
                var empAdvisorJson = await empAdvisorResp.Content.ReadFromJsonAsync<ProductAiAdvisorResponseDto>();
                Assert.NotNull(empAdvisorJson);
                Assert.Equal(0m, empAdvisorJson!.Summary.TotalCostValue);

                var upsellResp = await client.PostAsJsonAsync("/api/chat/suggest-order-upsell", new OrderUpsellRequestDto
                {
                    CartProductIds = new List<int> { p1Id }
                });
                Assert.Equal(HttpStatusCode.OK, upsellResp.StatusCode);
                var upsellJson = await upsellResp.Content.ReadFromJsonAsync<OrderUpsellResponseDto>();
                Assert.NotNull(upsellJson);
                Assert.DoesNotContain(upsellJson!.Suggestions, s => s.ProductId == p1Id || s.ProductId == expiredId);

                var invCopilotResp = await client.PostAsJsonAsync("/api/chat/copilot", new ModuleCopilotRequestDto
                {
                    Module = "inventory",
                    TaskType = "restock_forecast"
                });
                Assert.Equal(HttpStatusCode.OK, invCopilotResp.StatusCode);
                var invCopilotJson = await invCopilotResp.Content.ReadFromJsonAsync<ModuleCopilotResponseDto>();
                Assert.NotNull(invCopilotJson);
                Assert.DoesNotContain("Nhập:", invCopilotJson!.ContextMetricsSummary);
                Assert.DoesNotContain("Xuất:", invCopilotJson.ContextMetricsSummary);

                // [P1-10]: Concurrent WarehouseChatContextBuilder calls across separate DbContexts must remain thread-safe,
                // execute SQL Server aggregations cleanly, and hide cost/capital metrics for non-privileged roles.
                await using (var cfgCtx = new AppDbContext(opts))
                {
                    if (!await cfgCtx.AiApiConfigs.AnyAsync())
                    {
                        cfgCtx.AiApiConfigs.Add(new AiApiConfig { ProviderName = "Gemini", ModelName = "fake-model", IsEnabled = true });
                        await cfgCtx.SaveChangesAsync();
                    }
                }
                var capturedPrompts = new System.Collections.Concurrent.ConcurrentBag<(bool IsAdmin, string SystemPrompt)>();
                var fakeGateway = new CapturingLlmGateway(sys => capturedPrompts.Add((sys.Contains("(Admin)"), sys)));
                var emptyCfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["AiSecurity:AnonymizePiiBeforeExternalCall"] = "true"
                }).Build();

                var concurrentTasks = Enumerable.Range(0, 6).Select(async idx =>
                {
                    bool asAdmin = idx % 2 == 0;
                    await using var taskCtx = new AppDbContext(opts);
                    var svc = new AiChatService(taskCtx, emptyCfg, new AuditLogService(taskCtx), fakeGateway);
                    return await svc.AskAsync(
                        new ChatAskRequestDto { Message = "Tóm tắt kho" },
                        asAdmin ? "admin@kho.test" : "nv@kho.test",
                        asAdmin);
                }).ToList();

                var concurrentResults = await Task.WhenAll(concurrentTasks);
                Assert.All(concurrentResults, r => Assert.True(r.Success, r.ErrorMessage));
                Assert.Contains(capturedPrompts, p => p.IsAdmin && p.SystemPrompt.Contains("Vốn kho:") && p.SystemPrompt.Contains("Giá vốn:"));
                Assert.All(capturedPrompts.Where(p => !p.IsAdmin), p =>
                {
                    Assert.DoesNotContain("Vốn kho:", p.SystemPrompt);
                    Assert.DoesNotContain("Giá vốn:", p.SystemPrompt);
                });

                var ordCopilotResp = await client.PostAsJsonAsync("/api/chat/copilot", new ModuleCopilotRequestDto
                {
                    Module = "orders",
                    TaskType = "customer_message"
                });
                Assert.Equal(HttpStatusCode.OK, ordCopilotResp.StatusCode);

                // 9. Test CRM Customers & Procurement Suppliers Copilot
                int custId, supId;
                await using (var ctx3 = new AppDbContext(opts))
                {
                    var cust = new Customer { Name = "Trần Thị VIP", Phone = "0901234567", TotalPurchased = 15000000m };
                    var sup = new Supplier { Name = "NCC Đại Phát", Phone = "0908889999" };
                    ctx3.Customers.Add(cust);
                    ctx3.Suppliers.Add(sup);
                    await ctx3.SaveChangesAsync();
                    custId = cust.Id;
                    supId = sup.Id;
                }

                var custCopilotResp = await client.PostAsJsonAsync("/api/chat/copilot", new ModuleCopilotRequestDto
                {
                    Module = "customers",
                    TaskType = "single_customer_pitch",
                    EntityIds = new List<int> { custId }
                });
                Assert.Equal(HttpStatusCode.OK, custCopilotResp.StatusCode);
                var custCopilotJson = await custCopilotResp.Content.ReadFromJsonAsync<ModuleCopilotResponseDto>();
                Assert.NotNull(custCopilotJson);
                Assert.Contains("KH", custCopilotJson!.ContextMetricsSummary);

                var supCopilotResp = await client.PostAsJsonAsync("/api/chat/copilot", new ModuleCopilotRequestDto
                {
                    Module = "suppliers",
                    TaskType = "draft_purchase_order",
                    EntityIds = new List<int> { supId }
                });
                Assert.Equal(HttpStatusCode.OK, supCopilotResp.StatusCode);
                var supCopilotJson = await supCopilotResp.Content.ReadFromJsonAsync<ModuleCopilotResponseDto>();
                Assert.NotNull(supCopilotJson);
                Assert.Contains("nhà cung cấp", supCopilotJson!.ContextMetricsSummary);
            }
            finally
            {
                if (!string.IsNullOrWhiteSpace(connStr))
                {
                    await CleanupDbAsync(connStr);
                }
            }
        }

        private sealed class CapturingLlmGateway : ILlmGatewayService
        {
            private readonly Action<string> _onPrompt;
            public CapturingLlmGateway(Action<string> onPrompt) => _onPrompt = onPrompt;

            public Task<AiApiConfig> GetOrCreateConfigAsync() =>
                Task.FromResult(new AiApiConfig { IsEnabled = true, ModelName = "fake-model" });

            public AiConfigSecretStatus GetSecretStatus(AiApiConfig cfg) =>
                new() { HasApiKey = true, MaskedApiKey = "AIza***test" };

            public string ProtectApiKey(string? plainKey) => plainKey ?? string.Empty;

            public Task<ServiceResult<TestAiConnectionResponseDto>> TestConnectionAsync(
                TestAiConnectionRequestDto? request,
                AiApiConfig config,
                CancellationToken cancellationToken = default) =>
                Task.FromResult(ServiceResult<TestAiConnectionResponseDto>.Ok(new TestAiConnectionResponseDto { Ok = true }));

            public Task<LlmGatewayResult> GenerateAsync(
                string systemInstruction,
                string userPrompt,
                int maxOutputTokens = 1400,
                CancellationToken cancellationToken = default)
            {
                _onPrompt(systemInstruction);
                return Task.FromResult(new LlmGatewayResult { Success = true, Content = "ok", ModelUsed = "fake-model" });
            }

            public Task<LlmGatewayResult> GenerateAsync(
                string systemInstruction,
                IReadOnlyList<ChatHistoryItemDto>? history,
                string userPrompt,
                int maxOutputTokens = 1400,
                CancellationToken cancellationToken = default)
            {
                _onPrompt(systemInstruction);
                return Task.FromResult(new LlmGatewayResult { Success = true, Content = "ok", ModelUsed = "fake-model" });
            }
        }
    }
}
