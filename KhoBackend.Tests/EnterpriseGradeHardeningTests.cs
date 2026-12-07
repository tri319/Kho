using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using KhoBackend.Data;
using KhoBackend.DTOs.Auth;
using KhoBackend.DTOs.Catalog;
using KhoBackend.DTOs.Common;
using KhoBackend.DTOs.Inventory;
using KhoBackend.DTOs.Orders;
using KhoBackend.DTOs.Partners;
using KhoBackend.Helpers;
using KhoBackend.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KhoBackend.Tests
{
    [Collection("EnvDependentTests")]
    public class EnterpriseGradeHardeningTests
    {
        private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true
        };

        private static WebApplicationFactory<Program> CreateFactory(
            string dbName,
            string tempRoot,
            out string connStr,
            Dictionary<string, string?>? extraConfig = null)
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("JWT_SECRET_KEY")))
            {
                Environment.SetEnvironmentVariable("JWT_SECRET_KEY", "TestSecretKeyForUnitTestingWhichIsAtLeast32CharsLong!");
            }
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_USER", "ent-admin@kho.test");
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_PASSWORD", "EntAdmin@2026!");

            connStr = SqlServerTestDb.BuildTestConnectionString(dbName);
            var capturedConnStr = connStr;
            var webRoot = Path.Combine(tempRoot, "wwwroot");
            Directory.CreateDirectory(webRoot);

            return new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
            {
                host.UseEnvironment("Production");
                host.UseWebRoot(webRoot);
                host.ConfigureAppConfiguration((_, config) =>
                {
                    var dict = new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:DefaultConnection"] = capturedConnStr,
                        ["SeedDemoData"] = "false",
                        ["Jwt:Issuer"] = "KhoAppBackend",
                        ["Jwt:Audience"] = "KhoAppClients",
                        ["DataProtection:KeysDirectory"] = Path.Combine(tempRoot, "keys"),
                        ["Logging:RollingFile:Directory"] = Path.Combine(tempRoot, "logs"),
                        ["Metrics:ScrapeApiKey"] = "TestScrapeKey-KhoXR-2026"
                    };
                    if (extraConfig != null)
                    {
                        foreach (var kv in extraConfig)
                        {
                            dict[kv.Key] = kv.Value;
                        }
                    }
                    config.AddInMemoryCollection(dict);
                });
            });
        }

        private static async Task<LoginResponseDto> LoginAsync(HttpClient client, string email, string password, string? userAgent = null)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/login")
            {
                Content = JsonContent.Create(new LoginRequestDto { Email = email, Password = password })
            };
            if (!string.IsNullOrWhiteSpace(userAgent))
            {
                req.Headers.TryAddWithoutValidation("User-Agent", userAgent);
            }

            var res = await client.SendAsync(req);
            res.EnsureSuccessStatusCode();
            var dto = await res.Content.ReadFromJsonAsync<LoginResponseDto>(JsonOpts);
            Assert.NotNull(dto);
            Assert.False(string.IsNullOrWhiteSpace(dto!.Token));
            Assert.False(string.IsNullOrWhiteSpace(dto.RefreshToken));
            return dto;
        }

        private static async Task<(int CategoryId, int CustomerId)> SeedBaseCatalogAndCustomerAsync(WebApplicationFactory<Program> factory)
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var cat = new Category { Name = "Danh mục Enterprise Test", Description = "Test" };
            db.Categories.Add(cat);

            var customer = new Customer
            {
                Name = "Khách hàng Enterprise Test",
                Phone = "0909888777",
                Address = "TP.HCM"
            };
            db.Customers.Add(customer);

            await db.SaveChangesAsync();
            return (cat.Id, customer.Id);
        }

        private static byte[] CreatePngHeaderBytes(int width, int height)
        {
            using var ms = new MemoryStream();
            // PNG signature
            ms.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
            // IHDR chunk length = 13
            ms.Write(new byte[] { 0x00, 0x00, 0x00, 0x0D });
            // "IHDR"
            ms.Write(Encoding.ASCII.GetBytes("IHDR"));
            // Width & Height in big-endian
            var wBytes = BitConverter.GetBytes(width);
            var hBytes = BitConverter.GetBytes(height);
            if (BitConverter.IsLittleEndian)
            {
                Array.Reverse(wBytes);
                Array.Reverse(hBytes);
            }
            ms.Write(wBytes);
            ms.Write(hBytes);
            // Bit depth=8, color=6(RGBA), compression=0, filter=0, interlace=0 + 4-byte dummy CRC
            ms.Write(new byte[] { 8, 6, 0, 0, 0, 0x00, 0x00, 0x00, 0x00 });
            return ms.ToArray();
        }

        private static void CleanupTempRoot(string tempRoot)
        {
            try
            {
                if (Directory.Exists(tempRoot))
                {
                    Directory.Delete(tempRoot, recursive: true);
                }
            }
            catch
            {
                // Best-effort cleanup
            }
        }

        [Fact]
        public async Task Test1_RefreshToken_Rotation_And_ReuseDetection_RevokesFamily_And_BlocksAccessToken()
        {
            var dbName = $"KhoDb_Test_Ent1_{Guid.NewGuid():N}";
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoTest_{Guid.NewGuid():N}");
            try
            {
                using var factory = CreateFactory(dbName, tempRoot, out _);
                var client = factory.CreateClient();

                var login = await LoginAsync(client, "ent-admin@kho.test", "EntAdmin@2026!", "TestDevice-A");
                var rt1 = login.RefreshToken!;

                // Rotate 1 -> rt2
                var rotateRes = await client.PostAsJsonAsync("/api/Auth/refresh", new RefreshTokenRequestDto { RefreshToken = rt1 });
                Assert.Equal(HttpStatusCode.OK, rotateRes.StatusCode);
                var rotated = await rotateRes.Content.ReadFromJsonAsync<LoginResponseDto>(JsonOpts);
                Assert.NotNull(rotated);
                Assert.NotEqual(rt1, rotated!.RefreshToken);

                // Verify access token rt2 works before reuse
                using (var okReq = new HttpRequestMessage(HttpMethod.Get, "/api/Auth/Me"))
                {
                    okReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", rotated.Token);
                    var meOk = await client.SendAsync(okReq);
                    Assert.Equal(HttpStatusCode.OK, meOk.StatusCode);
                }

                // Reuse detection: replay old rt1 -> must return 401 and revoke entire family + bump TokenVersion
                var reuseRes = await client.PostAsJsonAsync("/api/Auth/refresh", new RefreshTokenRequestDto { RefreshToken = rt1 });
                Assert.Equal(HttpStatusCode.Unauthorized, reuseRes.StatusCode);

                // Even legitimate rt2 from the compromised family must now fail
                var rt2Res = await client.PostAsJsonAsync("/api/Auth/refresh", new RefreshTokenRequestDto { RefreshToken = rotated.RefreshToken });
                Assert.Equal(HttpStatusCode.Unauthorized, rt2Res.StatusCode);

                // Existing access token must be rejected due to bumped TokenVersion
                using (var blockedReq = new HttpRequestMessage(HttpMethod.Get, "/api/Auth/Me"))
                {
                    blockedReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", rotated.Token);
                    var meBlocked = await client.SendAsync(blockedReq);
                    Assert.Equal(HttpStatusCode.Unauthorized, meBlocked.StatusCode);
                }

                // Metrics counter incremented
                using var metricsReq = new HttpRequestMessage(HttpMethod.Get, "/metrics");
                metricsReq.Headers.TryAddWithoutValidation("X-Metrics-Key", "TestScrapeKey-KhoXR-2026");
                var metricsRes = await client.SendAsync(metricsReq);
                Assert.Equal(HttpStatusCode.OK, metricsRes.StatusCode);
                var metricsBody = await metricsRes.Content.ReadAsStringAsync();
                Assert.Contains("khoxr_token_reuse_alerts_total", metricsBody);
                Assert.Contains("khoxr_auth_failures_total", metricsBody);
            }
            finally
            {
                await SqlServerTestDb.DropDatabaseForceAsync(SqlServerTestDb.BuildTestConnectionString(dbName), dbName);
                CleanupTempRoot(tempRoot);
            }
        }

        [Fact]
        public async Task Test2_PerDevice_SessionRevocation_RevokesTargetSession_KeepsOtherDeviceAlive()
        {
            var dbName = $"KhoDb_Test_Ent2_{Guid.NewGuid():N}";
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoTest_{Guid.NewGuid():N}");
            try
            {
                using var factory = CreateFactory(dbName, tempRoot, out _);
                var client = factory.CreateClient();

                var loginA = await LoginAsync(client, "ent-admin@kho.test", "EntAdmin@2026!", "Chrome-Desktop-A");
                var loginB = await LoginAsync(client, "ent-admin@kho.test", "EntAdmin@2026!", "Flutter-Android-B");

                using var sessionsReq = new HttpRequestMessage(HttpMethod.Get, "/api/Auth/sessions");
                sessionsReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginB.Token);
                sessionsReq.Headers.TryAddWithoutValidation("X-Refresh-Token", loginB.RefreshToken!);
                var sessionsRes = await client.SendAsync(sessionsReq);
                Assert.Equal(HttpStatusCode.OK, sessionsRes.StatusCode);

                var sessions = await sessionsRes.Content.ReadFromJsonAsync<List<UserSessionDto>>(JsonOpts);
                Assert.NotNull(sessions);
                Assert.Equal(2, sessions!.Count);

                var sessionA = sessions.First(s => !s.IsCurrentSession);
                var sessionB = sessions.First(s => s.IsCurrentSession);
                Assert.NotEqual(sessionA.Id, sessionB.Id);

                // Revoke Session A from Session B
                using var revokeReq = new HttpRequestMessage(HttpMethod.Delete, $"/api/Auth/sessions/{sessionA.Id}");
                revokeReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginB.Token);
                var revokeRes = await client.SendAsync(revokeReq);
                Assert.Equal(HttpStatusCode.OK, revokeRes.StatusCode);

                // Session A's refresh token must be rejected
                var refreshARes = await client.PostAsJsonAsync("/api/Auth/refresh", new RefreshTokenRequestDto { RefreshToken = loginA.RefreshToken });
                Assert.Equal(HttpStatusCode.Unauthorized, refreshARes.StatusCode);

                // Session B's refresh token must still succeed
                var refreshBRes = await client.PostAsJsonAsync("/api/Auth/refresh", new RefreshTokenRequestDto { RefreshToken = loginB.RefreshToken });
                Assert.Equal(HttpStatusCode.OK, refreshBRes.StatusCode);
            }
            finally
            {
                await SqlServerTestDb.DropDatabaseForceAsync(SqlServerTestDb.BuildTestConnectionString(dbName), dbName);
                CleanupTempRoot(tempRoot);
            }
        }

        [Fact]
        public async Task Test3_IdempotencyKey_ConcurrentReplay_CreatesSingleOrder_And_PayloadMismatchReturns422()
        {
            var dbName = $"KhoDb_Test_Ent3_{Guid.NewGuid():N}";
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoTest_{Guid.NewGuid():N}");
            try
            {
                using var factory = CreateFactory(dbName, tempRoot, out _);
                var (catId, customerId) = await SeedBaseCatalogAndCustomerAsync(factory);

                var client = factory.CreateClient();
                var login = await LoginAsync(client, "ent-admin@kho.test", "EntAdmin@2026!");
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);

                // Create product with stock 50
                var prodRes = await client.PostAsJsonAsync("/api/Products", new CreateProductDto
                {
                    Sku = "IDEMP-SKU-01",
                    Name = "Sản phẩm Idempotency",
                    CategoryId = catId,
                    Price = 100000m,
                    CostPrice = 70000m,
                    StockQuantity = 50
                });
                prodRes.EnsureSuccessStatusCode();
                var product = await prodRes.Content.ReadFromJsonAsync<ProductDto>(JsonOpts);
                Assert.NotNull(product);

                var idempKey = $"order-key-{Guid.NewGuid():N}";
                var payload = new CreateOrderDto
                {
                    CustomerId = customerId,
                    Status = "PROCESSING",
                    OrderItems = new List<CreateOrderItemDto>
                    {
                        new() { ProductId = product!.Id, Quantity = 3 }
                    }
                };

                // Fire 5 parallel requests with the exact same Idempotency-Key
                var tasks = Enumerable.Range(0, 5).Select(async _ =>
                {
                    using var req = new HttpRequestMessage(HttpMethod.Post, "/api/Orders")
                    {
                        Content = JsonContent.Create(payload)
                    };
                    req.Headers.TryAddWithoutValidation("Idempotency-Key", idempKey);
                    return await client.SendAsync(req);
                }).ToArray();

                var responses = await Task.WhenAll(tasks);
                Assert.All(responses, r => Assert.True(
                    r.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK or HttpStatusCode.Conflict,
                    $"Unexpected status {r.StatusCode}"));

                // Repeat one more sequential request to guarantee cached replay
                using (var replayReq = new HttpRequestMessage(HttpMethod.Post, "/api/Orders")
                {
                    Content = JsonContent.Create(payload)
                })
                {
                    replayReq.Headers.TryAddWithoutValidation("Idempotency-Key", idempKey);
                    var replayRes = await client.SendAsync(replayReq);
                    Assert.Equal(HttpStatusCode.Created, replayRes.StatusCode);
                    Assert.True(replayRes.Headers.TryGetValues("X-Idempotency-Replayed", out var vals));
                    Assert.Contains("true", vals!);
                }

                // Reuse same Idempotency-Key with different payload -> 422 UnprocessableEntity
                var tamperedPayload = new CreateOrderDto
                {
                    CustomerId = customerId,
                    Status = "PROCESSING",
                    OrderItems = new List<CreateOrderItemDto>
                    {
                        new() { ProductId = product.Id, Quantity = 4 }
                    }
                };
                using (var mismatchReq = new HttpRequestMessage(HttpMethod.Post, "/api/Orders")
                {
                    Content = JsonContent.Create(tamperedPayload)
                })
                {
                    mismatchReq.Headers.TryAddWithoutValidation("Idempotency-Key", idempKey);
                    var mismatchRes = await client.SendAsync(mismatchReq);
                    Assert.Equal(HttpStatusCode.UnprocessableEntity, mismatchRes.StatusCode);
                }

                // Verify exactly 1 order in SQL Server and stock deducted once (50 - 3 = 47)
                using var verifyScope = factory.Services.CreateScope();
                var db = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
                Assert.Equal(1, await db.Orders.CountAsync());
                var dbProduct = await db.Products.AsNoTracking().FirstAsync(p => p.Id == product.Id);
                Assert.Equal(47, dbProduct.StockQuantity);
            }
            finally
            {
                await SqlServerTestDb.DropDatabaseForceAsync(SqlServerTestDb.BuildTestConnectionString(dbName), dbName);
                CleanupTempRoot(tempRoot);
            }
        }

        [Fact]
        public async Task Test4_PartialOrderReturn_RestocksInventory_BlocksOverReturn_And_AutoRefundsLedger()
        {
            var dbName = $"KhoDb_Test_Ent4_{Guid.NewGuid():N}";
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoTest_{Guid.NewGuid():N}");
            try
            {
                using var factory = CreateFactory(dbName, tempRoot, out _);
                var (catId, customerId) = await SeedBaseCatalogAndCustomerAsync(factory);

                var client = factory.CreateClient();
                var login = await LoginAsync(client, "ent-admin@kho.test", "EntAdmin@2026!");
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);

                var prodRes = await client.PostAsJsonAsync("/api/Products", new CreateProductDto
                {
                    Sku = "RET-SKU-01",
                    Name = "Sản phẩm Hoàn Trả",
                    CategoryId = catId,
                    Price = 100000m,
                    CostPrice = 60000m,
                    StockQuantity = 20
                });
                prodRes.EnsureSuccessStatusCode();
                var product = (await prodRes.Content.ReadFromJsonAsync<ProductDto>(JsonOpts))!;

                // Create order of qty 5 (500,000) paid in full (500,000), then complete it
                var orderRes = await client.PostAsJsonAsync("/api/Orders", new CreateOrderDto
                {
                    CustomerId = customerId,
                    Status = "PROCESSING",
                    InitialPaidAmount = 500000m,
                    PaymentMethod = "BankTransfer",
                    OrderItems = new List<CreateOrderItemDto> { new() { ProductId = product.Id, Quantity = 5 } }
                });
                orderRes.EnsureSuccessStatusCode();
                var order = (await orderRes.Content.ReadFromJsonAsync<OrderDto>(JsonOpts))!;

                var shipRes = await client.PutAsJsonAsync($"/api/Orders/{order.Id}/Payment", new UpdateOrderPaymentDto { Status = "SHIPPED" });
                shipRes.EnsureSuccessStatusCode();
                var completeRes = await client.PutAsJsonAsync($"/api/Orders/{order.Id}/Payment", new UpdateOrderPaymentDto { Status = "COMPLETED" });
                completeRes.EnsureSuccessStatusCode();

                // Partial return of 2 units (200,000 refund), restock = true
                var ret1Res = await client.PostAsJsonAsync($"/api/Orders/{order.Id}/returns", new CreateOrderReturnDto
                {
                    Reason = "Khách đổi ý 2 sản phẩm nguyên seal",
                    Items = new List<CreateOrderReturnItemDto>
                    {
                        new() { ProductId = product.Id, Quantity = 2, RestockToInventory = true }
                    }
                });
                Assert.Equal(HttpStatusCode.Created, ret1Res.StatusCode);
                var ret1 = (await ret1Res.Content.ReadFromJsonAsync<OrderReturnDto>(JsonOpts))!;
                Assert.Equal(200000m, ret1.TotalRefundAmount);
                Assert.Equal(200000m, ret1.RefundedCashAmount);

                // Attempt over-return of 4 more (3 remaining < 4) -> must be rejected with 400
                var overRetRes = await client.PostAsJsonAsync($"/api/Orders/{order.Id}/returns", new CreateOrderReturnDto
                {
                    Reason = "Thử trả vượt số đã mua",
                    Items = new List<CreateOrderReturnItemDto>
                    {
                        new() { ProductId = product.Id, Quantity = 4, RestockToInventory = true }
                    }
                });
                Assert.Equal(HttpStatusCode.BadRequest, overRetRes.StatusCode);

                // Verify DB state: stock = 20 - 5 + 2 = 17, Order Total = 300k, PaidAmount = 300k, negative ledger entry + ORDER_RETURN inventory tx
                using var scope = factory.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var dbProd = await db.Products.AsNoTracking().FirstAsync(p => p.Id == product.Id);
                Assert.Equal(17, dbProd.StockQuantity);

                var dbOrder = await db.Orders.AsNoTracking().FirstAsync(o => o.Id == order.Id);
                Assert.Equal(500000m, dbOrder.TotalAmount);
                Assert.Equal(300000m, dbOrder.PaidAmount);

                var negativePayments = await db.OrderPayments.AsNoTracking()
                    .Where(p => p.OrderId == order.Id && p.Amount < 0)
                    .ToListAsync();
                Assert.Single(negativePayments);
                Assert.Equal(-200000m, negativePayments[0].Amount);

                var returnTx = await db.InventoryTransactions.AsNoTracking()
                    .Where(t => t.ProductId == product.Id && t.ReferenceType == "ORDER_RETURN")
                    .ToListAsync();
                Assert.Single(returnTx);
                Assert.Equal(2, returnTx[0].Quantity);
            }
            finally
            {
                await SqlServerTestDb.DropDatabaseForceAsync(SqlServerTestDb.BuildTestConnectionString(dbName), dbName);
                CleanupTempRoot(tempRoot);
            }
        }

        [Fact]
        public async Task Test5_ProductBatch_FefoDeduction_ConsumesEarliestExpiringBatchFirst()
        {
            var dbName = $"KhoDb_Test_Ent5_{Guid.NewGuid():N}";
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoTest_{Guid.NewGuid():N}");
            try
            {
                using var factory = CreateFactory(dbName, tempRoot, out _);
                var (catId, customerId) = await SeedBaseCatalogAndCustomerAsync(factory);

                var client = factory.CreateClient();
                var login = await LoginAsync(client, "ent-admin@kho.test", "EntAdmin@2026!");
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);

                var prodRes = await client.PostAsJsonAsync("/api/Products", new CreateProductDto
                {
                    Sku = "FEFO-MILK-01",
                    Name = "Sữa Thanh Trùng FEFO",
                    CategoryId = catId,
                    Price = 50000m,
                    CostPrice = 30000m,
                    StockQuantity = 0
                });
                prodRes.EnsureSuccessStatusCode();
                var product = (await prodRes.Content.ReadFromJsonAsync<ProductDto>(JsonOpts))!;

                var now = DateTime.UtcNow.Date;
                // Import Batch B (expires in 60 days, 10 units) FIRST, then Batch A (expires in 5 days, 10 units) SECOND
                var importB = await client.PostAsJsonAsync("/api/InventoryVouchers", new CreateVoucherRequestDto
                {
                    Type = "IN",
                    Note = "Nhập lô B hạn dài",
                    Items = new List<VoucherItemRequestDto>
                    {
                        new()
                        {
                            ProductId = product.Id,
                            Quantity = 10,
                            UnitPrice = 30000m,
                            BatchNumber = "LOT-B-LONG",
                            ExpiryDate = now.AddDays(60)
                        }
                    }
                });
                importB.EnsureSuccessStatusCode();

                var importA = await client.PostAsJsonAsync("/api/InventoryVouchers", new CreateVoucherRequestDto
                {
                    Type = "IN",
                    Note = "Nhập lô A cận date",
                    Items = new List<VoucherItemRequestDto>
                    {
                        new()
                        {
                            ProductId = product.Id,
                            Quantity = 10,
                            UnitPrice = 30000m,
                            BatchNumber = "LOT-A-SHORT",
                            ExpiryDate = now.AddDays(5)
                        }
                    }
                });
                importA.EnsureSuccessStatusCode();

                // Sell 12 units -> FEFO must consume all 10 of LOT-A-SHORT first, and 2 of LOT-B-LONG (leaving 8)
                var orderRes = await client.PostAsJsonAsync("/api/Orders", new CreateOrderDto
                {
                    CustomerId = customerId,
                    Status = "PROCESSING",
                    OrderItems = new List<CreateOrderItemDto> { new() { ProductId = product.Id, Quantity = 12 } }
                });
                orderRes.EnsureSuccessStatusCode();

                var batchesRes = await client.GetAsync($"/api/Products/{product.Id}/batches");
                batchesRes.EnsureSuccessStatusCode();
                var batches = (await batchesRes.Content.ReadFromJsonAsync<List<ProductBatchDto>>(JsonOpts))!;

                var lotA = batches.Single(b => b.BatchNumber == "LOT-A-SHORT");
                var lotB = batches.Single(b => b.BatchNumber == "LOT-B-LONG");
                Assert.Equal(0, lotA.Quantity);
                Assert.Equal(8, lotB.Quantity);
            }
            finally
            {
                await SqlServerTestDb.DropDatabaseForceAsync(SqlServerTestDb.BuildTestConnectionString(dbName), dbName);
                CleanupTempRoot(tempRoot);
            }
        }

        [Fact]
        public async Task Test6_Upload_RejectsImagePixelBomb_And_EnforcesUploadQuotaRateLimit()
        {
            var dbName = $"KhoDb_Test_Ent6_{Guid.NewGuid():N}";
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoTest_{Guid.NewGuid():N}");
            try
            {
                var extraConfig = new Dictionary<string, string?>
                {
                    ["RateLimiting:UploadRequestsPerMinute"] = "2"
                };
                using var factory = CreateFactory(dbName, tempRoot, out _, extraConfig);
                var client = factory.CreateClient();
                var login = await LoginAsync(client, "ent-admin@kho.test", "EntAdmin@2026!");
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);

                // 1) Pixel bomb: 20,000 x 20,000 PNG (< 100 bytes file size, claims 400MP!) -> 400 Bad Request
                var bombPng = CreatePngHeaderBytes(20000, 20000);
                using (var content = new MultipartFormDataContent())
                {
                    var fileContent = new ByteArrayContent(bombPng);
                    fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
                    content.Add(fileContent, "file", "bomb.png");

                    var bombRes = await client.PostAsync("/api/Upload?folder=products", content);
                    Assert.Equal(HttpStatusCode.BadRequest, bombRes.StatusCode);
                }

                // 2) Valid 100 x 100 PNG -> 200 OK (consumes 2nd token of upload_quota)
                var validPng = CreatePngHeaderBytes(100, 100);
                using (var content = new MultipartFormDataContent())
                {
                    var fileContent = new ByteArrayContent(validPng);
                    fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
                    content.Add(fileContent, "file", "valid.png");

                    var okRes = await client.PostAsync("/api/Upload?folder=products", content);
                    Assert.Equal(HttpStatusCode.OK, okRes.StatusCode);
                }

                // 3) Third upload request within 1 minute exceeds PermitLimit = 2 -> 429 TooManyRequests
                using (var content = new MultipartFormDataContent())
                {
                    var fileContent = new ByteArrayContent(validPng);
                    fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
                    content.Add(fileContent, "file", "third.png");

                    var limitRes = await client.PostAsync("/api/Upload?folder=products", content);
                    Assert.Equal(HttpStatusCode.TooManyRequests, limitRes.StatusCode);
                }
            }
            finally
            {
                await SqlServerTestDb.DropDatabaseForceAsync(SqlServerTestDb.BuildTestConnectionString(dbName), dbName);
                CleanupTempRoot(tempRoot);
            }
        }

        [Fact]
        public async Task Test7_KeysetPagination_ProductsAndOrders_NoDuplicates_And_MetricsEndpointProtected()
        {
            var dbName = $"KhoDb_Test_Ent7_{Guid.NewGuid():N}";
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoTest_{Guid.NewGuid():N}");
            try
            {
                using var factory = CreateFactory(dbName, tempRoot, out _);
                var (catId, customerId) = await SeedBaseCatalogAndCustomerAsync(factory);

                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var adminLogin = await LoginAsync(client, "ent-admin@kho.test", "EntAdmin@2026!");

                // Unauthenticated /metrics -> 401
                Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/metrics")).StatusCode);

                // Verify X-Metrics-Key works cleanly without Bearer token
                using (var scrapeReq = new HttpRequestMessage(HttpMethod.Get, "/metrics"))
                {
                    scrapeReq.Headers.TryAddWithoutValidation("X-Metrics-Key", "TestScrapeKey-KhoXR-2026");
                    Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(scrapeReq)).StatusCode);
                }

                // Create Employee user & verify Employee calling /metrics -> 403
                using (var createEmpReq = new HttpRequestMessage(HttpMethod.Post, "/api/Users")
                {
                    Content = JsonContent.Create(new RegisterOrCreateUserDto
                    {
                        Name = "Nhân viên Metrics",
                        Email = "emp-metrics@kho.test",
                        Password = "EmpPassword@123!",
                        Role = "Employee"
                    })
                })
                {
                    createEmpReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminLogin.Token);
                    var empCreateRes = await client.SendAsync(createEmpReq);
                    empCreateRes.EnsureSuccessStatusCode();
                }

                var empLogin = await LoginAsync(client, "emp-metrics@kho.test", "EmpPassword@123!");
                using (var empMetricsReq = new HttpRequestMessage(HttpMethod.Get, "/metrics"))
                {
                    empMetricsReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", empLogin.Token);
                    Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(empMetricsReq)).StatusCode);
                }

                // Seed 5 products and 3 orders for keyset pagination traversal
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminLogin.Token);
                var productIds = new List<int>();
                for (int i = 1; i <= 5; i++)
                {
                    var pr = await client.PostAsJsonAsync("/api/Products", new CreateProductDto
                    {
                        Sku = $"KS-{i:D3}",
                        Name = $"Keyset Product {i}",
                        CategoryId = catId,
                        Price = 10000m * i,
                        CostPrice = 5000m * i,
                        StockQuantity = 50
                    });
                    pr.EnsureSuccessStatusCode();
                    var p = (await pr.Content.ReadFromJsonAsync<ProductDto>(JsonOpts))!;
                    productIds.Add(p.Id);
                }

                for (int i = 0; i < 3; i++)
                {
                    var or = await client.PostAsJsonAsync("/api/Orders", new CreateOrderDto
                    {
                        CustomerId = customerId,
                        Status = "PROCESSING",
                        OrderItems = new List<CreateOrderItemDto> { new() { ProductId = productIds[0], Quantity = 1 } }
                    });
                    or.EnsureSuccessStatusCode();
                }

                // Keyset traverse Products (pageSize=2 -> 2 + 2 + 1 = 5 unique items)
                var seenProducts = new List<int>();
                int? afterId = null;
                DateTime? cursorDate = null;
                for (int hop = 0; hop < 5; hop++)
                {
                    var url = afterId.HasValue
                        ? $"/api/Products/paged?afterId={afterId.Value}&pageSize=2&sortBy=id_desc"
                        : "/api/Products/paged?page=1&pageSize=2&sortBy=id_desc";
                    var pageRes = await client.GetAsync(url);
                    pageRes.EnsureSuccessStatusCode();
                    var pageDto = (await pageRes.Content.ReadFromJsonAsync<PagedResultDto<ProductDto>>(JsonOpts))!;
                    seenProducts.AddRange(pageDto.Items.Select(x => x.Id));
                    if (!pageDto.HasNextPage || !pageDto.NextCursorId.HasValue) break;
                    afterId = pageDto.NextCursorId;
                }
                Assert.Equal(5, seenProducts.Distinct().Count());
                Assert.Equal(5, seenProducts.Count);

                // Keyset traverse Orders (pageSize=2 -> 2 + 1 = 3 unique items)
                var seenOrders = new List<int>();
                afterId = null;
                cursorDate = null;
                for (int hop = 0; hop < 4; hop++)
                {
                    var url = afterId.HasValue && cursorDate.HasValue
                        ? $"/api/Orders/paged?afterId={afterId.Value}&cursorDate={Uri.EscapeDataString(cursorDate.Value.ToString("O"))}&pageSize=2"
                        : "/api/Orders/paged?page=1&pageSize=2";
                    var orderPageRes = await client.GetAsync(url);
                    orderPageRes.EnsureSuccessStatusCode();
                    var orderPage = (await orderPageRes.Content.ReadFromJsonAsync<PagedResultDto<OrderDto>>(JsonOpts))!;
                    seenOrders.AddRange(orderPage.Items.Select(x => x.Id));
                    if (!orderPage.HasNextPage || !orderPage.NextCursorId.HasValue) break;
                    afterId = orderPage.NextCursorId;
                    cursorDate = orderPage.NextCursorDate;
                }
                Assert.Equal(3, seenOrders.Distinct().Count());
                Assert.Equal(3, seenOrders.Count);

                // Admin /metrics -> 200 OK with expected telemetry counters
                var adminMetricsRes = await client.GetAsync("/metrics");
                Assert.Equal(HttpStatusCode.OK, adminMetricsRes.StatusCode);
                var metricsText = await adminMetricsRes.Content.ReadAsStringAsync();
                Assert.Contains("khoxr_orders_created_total", metricsText);
                Assert.Contains("khoxr_http_request_duration_ms_count", metricsText);
            }
            finally
            {
                await SqlServerTestDb.DropDatabaseForceAsync(SqlServerTestDb.BuildTestConnectionString(dbName), dbName);
                CleanupTempRoot(tempRoot);
            }
        }

        [Fact]
        public async Task Test8_MigrationLockHelper_ConcurrentAcquire_SerializesExecutionWithoutOverlap()
        {
            var dbName = $"KhoDb_Test_Ent8_{Guid.NewGuid():N}";
            var connStr = SqlServerTestDb.BuildTestConnectionString(dbName);
            try
            {
                // Ensure DB exists first before parallel sp_getapplock acquisition inside that DB
                var options = new DbContextOptionsBuilder<AppDbContext>()
                    .UseSqlServer(connStr)
                    .Options;
                await using (var db = new AppDbContext(options))
                {
                    await db.Database.MigrateAsync();
                }

                int activeInsideCriticalSection = 0;
                int maxConcurrentObserved = 0;
                int totalExecutions = 0;
                var gate = new object();

                var workers = Enumerable.Range(0, 4).Select(_ =>
                    MigrationLockHelper.ExecuteWithMigrationLockAsync(connStr, null, async () =>
                    {
                        var current = Interlocked.Increment(ref activeInsideCriticalSection);
                        lock (gate)
                        {
                            if (current > maxConcurrentObserved) maxConcurrentObserved = current;
                        }
                        await Task.Delay(120);
                        Interlocked.Decrement(ref activeInsideCriticalSection);
                        Interlocked.Increment(ref totalExecutions);
                    })).ToArray();

                await Task.WhenAll(workers);

                Assert.Equal(1, maxConcurrentObserved);
                Assert.Equal(4, totalExecutions);
            }
            finally
            {
                await SqlServerTestDb.DropDatabaseForceAsync(SqlServerTestDb.BuildTestConnectionString(dbName), dbName);
            }
        }
    }
}
