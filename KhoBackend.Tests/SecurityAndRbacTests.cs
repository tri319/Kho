using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using KhoBackend.Data;
using KhoBackend.DTOs.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace KhoBackend.Tests
{
    [Collection("EnvDependentTests")]
    public class SecurityAndRbacTests
    {
        private static WebApplicationFactory<Program> CreateFactory(string dbName, out string connStr)
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("JWT_SECRET_KEY")))
            {
                Environment.SetEnvironmentVariable("JWT_SECRET_KEY", "TestSecretKeyForUnitTestingWhichIsAtLeast32CharsLong!");
            }
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_USER", "sec-admin@kho.test");
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_PASSWORD", "SecAdmin@2026!");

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
        public async Task SecurityControls_Rbac_PublicRegisterLocked_HttpOnlyCookie_AndLoginRateLimit()
        {
            var dbName = $"KhoDb_Sec_{Guid.NewGuid():N}"[..22];
            string? connStr = null;
            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, out connStr);
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

                // 1. Unauthenticated access to Admin endpoint -> 401
                var unauthResp = await client.GetAsync("/api/Users");
                Assert.Equal(HttpStatusCode.Unauthorized, unauthResp.StatusCode);

                // 2. Public registration is locked -> 403
                var regResp = await client.PostAsJsonAsync("/api/Auth/Register", new
                {
                    name = "Hacker",
                    email = "hacker@kho.test",
                    password = "Password123"
                });
                Assert.Equal(HttpStatusCode.Forbidden, regResp.StatusCode);

                // 3. Bootstrap Admin login -> 200 + HttpOnly cookie
                var loginResp = await client.PostAsJsonAsync("/api/Auth/Login", new
                {
                    email = "sec-admin@kho.test",
                    password = "SecAdmin@2026!"
                });
                var loginBody = await loginResp.Content.ReadAsStringAsync();
                Assert.True(loginResp.StatusCode == HttpStatusCode.OK, $"Login failed ({loginResp.StatusCode}): {loginBody}");
                Assert.True(loginResp.Headers.TryGetValues("Set-Cookie", out var cookies));
                Assert.Contains(cookies, c => c.Contains("kho_jwt=") && c.Contains("httponly", StringComparison.OrdinalIgnoreCase));

                var loginJson = JsonSerializer.Deserialize<JsonElement>(loginBody);
                var adminToken = loginJson.GetProperty("token").GetString()!;

                // 4. Admin creates Employee, then Employee gets 403 on /api/Users
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
                var createEmpResp = await client.PostAsJsonAsync("/api/Users", new
                {
                    name = "Nhân viên",
                    email = "emp@kho.test",
                    password = "EmpPassword123",
                    role = "Employee"
                });
                Assert.Equal(HttpStatusCode.OK, createEmpResp.StatusCode);

                var empLoginResp = await client.PostAsJsonAsync("/api/Auth/Login", new
                {
                    email = "emp@kho.test",
                    password = "EmpPassword123"
                });
                Assert.Equal(HttpStatusCode.OK, empLoginResp.StatusCode);
                var empToken = (await empLoginResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;

                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", empToken);
                var empUsersResp = await client.GetAsync("/api/Users");
                Assert.Equal(HttpStatusCode.Forbidden, empUsersResp.StatusCode);

                // 5. Rate limit on /api/Auth/Login (max 5 requests/minute -> 6th returns 429)
                client.DefaultRequestHeaders.Authorization = null;
                HttpStatusCode lastStatus = HttpStatusCode.OK;
                for (int i = 0; i < 6; i++)
                {
                    var attempt = await client.PostAsJsonAsync("/api/Auth/Login", new
                    {
                        email = "sec-admin@kho.test",
                        password = "WrongPassword!"
                    });
                    lastStatus = attempt.StatusCode;
                    if (lastStatus == HttpStatusCode.TooManyRequests) break;
                }
                Assert.Equal(HttpStatusCode.TooManyRequests, lastStatus);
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
        public async Task Stage1Hardening_TokenRevocation_SpoofedXff_MagicBytesUpload_GoogleLogin_AndCors()
        {
            var dbName = $"KhoDb_S1_{Guid.NewGuid():N}"[..22];
            string? connStr = null;
            string? uploadedFilePath = null;
            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, out connStr);
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

                // 1. Login & test logout-all immediate JWT revocation via TokenVersion
                var loginResp = await client.PostAsJsonAsync("/api/Auth/Login", new
                {
                    email = "sec-admin@kho.test",
                    password = "SecAdmin@2026!"
                });
                Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
                var token1 = (await loginResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;

                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token1);
                Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/Products")).StatusCode);

                var logoutAllResp = await client.PostAsync("/api/auth/logout-all", null);
                Assert.Equal(HttpStatusCode.OK, logoutAllResp.StatusCode);

                // Old token1 must immediately fail with 401
                Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/Products")).StatusCode);

                // 2. Re-login, change password -> token2 immediately revoked
                client.DefaultRequestHeaders.Authorization = null;
                var login2Resp = await client.PostAsJsonAsync("/api/Auth/Login", new
                {
                    email = "sec-admin@kho.test",
                    password = "SecAdmin@2026!"
                });
                Assert.Equal(HttpStatusCode.OK, login2Resp.StatusCode);
                var token2 = (await login2Resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token2);

                var changePwResp = await client.PutAsJsonAsync("/api/Auth/Password", new
                {
                    currentPassword = "SecAdmin@2026!",
                    newPassword = "SecAdminNew@2026!"
                });
                Assert.Equal(HttpStatusCode.OK, changePwResp.StatusCode);
                Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/Products")).StatusCode);

                // Re-login with new password for upload tests
                client.DefaultRequestHeaders.Authorization = null;
                var login3Resp = await client.PostAsJsonAsync("/api/Auth/Login", new
                {
                    email = "sec-admin@kho.test",
                    password = "SecAdminNew@2026!"
                });
                Assert.Equal(HttpStatusCode.OK, login3Resp.StatusCode);
                var token3 = (await login3Resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token3);

                // 3. Upload fake JPG containing HTML/script -> rejected (400)
                using (var fakeForm = new MultipartFormDataContent())
                {
                    var fakeBytes = Encoding.UTF8.GetBytes("<script>alert('xss')</script>");
                    fakeForm.Add(new ByteArrayContent(fakeBytes), "file", "evil.jpg");
                    var fakeUploadResp = await client.PostAsync("/api/Upload?folder=products", fakeForm);
                    Assert.Equal(HttpStatusCode.BadRequest, fakeUploadResp.StatusCode);
                }

                // 4. Upload valid PNG magic bytes + IHDR (100x100 px) -> accepted (200) and saved with GUID filename
                using (var pngForm = new MultipartFormDataContent())
                {
                    var pngBytes = new byte[]
                    {
                        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
                        0x00, 0x00, 0x00, 0x0D,
                        (byte)'I', (byte)'H', (byte)'D', (byte)'R',
                        0x00, 0x00, 0x00, 0x64,
                        0x00, 0x00, 0x00, 0x64,
                        0x08, 0x06, 0x00, 0x00, 0x00
                    };
                    pngForm.Add(new ByteArrayContent(pngBytes), "file", "../../my_evil_name.png");
                    var validUploadResp = await client.PostAsync("/api/Upload?folder=products", pngForm);
                    Assert.Equal(HttpStatusCode.OK, validUploadResp.StatusCode);
                    var uploadDto = await validUploadResp.Content.ReadFromJsonAsync<UploadResponseDto>();
                    Assert.NotNull(uploadDto);
                    Assert.DoesNotContain("my_evil_name", uploadDto!.FileName);
                    Assert.EndsWith(".png", uploadDto.FileName);

                    var env = factory.Services.GetRequiredService<IWebHostEnvironment>();
                    var webRoot = env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
                    uploadedFilePath = Path.Combine(webRoot, "uploads", "products", uploadDto.FileName);
                }

                // 5. Invalid GoogleLogin token -> 401 without ex.Message
                client.DefaultRequestHeaders.Authorization = null;
                var googleResp = await client.PostAsJsonAsync("/api/Auth/GoogleLogin", new { idToken = "invalid.jwt.token" });
                Assert.Equal(HttpStatusCode.Unauthorized, googleResp.StatusCode);

                // 6. CORS untrusted origin in Production -> no Access-Control-Allow-Origin header
                var corsReq = new HttpRequestMessage(HttpMethod.Get, "/health");
                corsReq.Headers.Add("Origin", "https://evil.example.com");
                var corsResp = await client.SendAsync(corsReq);
                Assert.False(corsResp.Headers.Contains("Access-Control-Allow-Origin"));

                // 7. ForwardedHeadersOptions keeps default loopback trust & ForwardLimit == 1
                var fwdOpts = factory.Services.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
                Assert.Equal(1, fwdOpts.ForwardLimit);
                Assert.NotEmpty(fwdOpts.KnownProxies);
                Assert.NotEmpty(fwdOpts.KnownNetworks);
            }
            finally
            {
                if (!string.IsNullOrWhiteSpace(uploadedFilePath) && File.Exists(uploadedFilePath))
                {
                    try { File.Delete(uploadedFilePath); } catch { }
                }
                if (!string.IsNullOrWhiteSpace(connStr))
                {
                    await CleanupDbAsync(connStr);
                }
            }
        }

        private sealed class SimulatedRemoteIpStartupFilter : IStartupFilter
        {
            private readonly IPAddress _remoteIp;
            public SimulatedRemoteIpStartupFilter(IPAddress remoteIp) => _remoteIp = remoteIp;

            public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
            {
                return app =>
                {
                    app.Use(async (ctx, nxt) =>
                    {
                        ctx.Connection.RemoteIpAddress = _remoteIp;
                        await nxt();
                    });
                    next(app);
                };
            }
        }

        [Fact]
        public async Task ForwardedHeaders_SpoofedXForwardedFor_FromUntrustedIp_CannotBypassLoginRateLimit()
        {
            var dbName = $"KhoDb_Xff_{Guid.NewGuid():N}"[..22];
            var connStr = SqlServerTestDb.BuildTestConnectionString(dbName);
            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("JWT_SECRET_KEY")))
                {
                    Environment.SetEnvironmentVariable("JWT_SECRET_KEY", "TestSecretKeyForUnitTestingWhichIsAtLeast32CharsLong!");
                }
                Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_USER", "xff-admin@kho.test");
                Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_PASSWORD", "XffAdmin@2026!");

                using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
                {
                    host.UseEnvironment("Production");
                    host.ConfigureAppConfiguration((_, config) =>
                    {
                        config.AddInMemoryCollection(new Dictionary<string, string?>
                        {
                            ["ConnectionStrings:DefaultConnection"] = connStr,
                            ["SeedDemoData"] = "false",
                            ["Jwt:Issuer"] = "KhoAppBackend",
                            ["Jwt:Audience"] = "KhoAppClients"
                        });
                    });
                    host.ConfigureServices(services =>
                    {
                        services.AddSingleton<IStartupFilter>(new SimulatedRemoteIpStartupFilter(IPAddress.Parse("198.51.100.50")));
                    });
                });

                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

                // Send 6 attempts from untrusted IP 198.51.100.50 with rotating X-Forwarded-For headers
                HttpStatusCode lastStatus = HttpStatusCode.OK;
                for (int i = 1; i <= 6; i++)
                {
                    var req = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/Login")
                    {
                        Content = JsonContent.Create(new { email = $"ghost{i}@kho.test", password = "WrongPassword!" })
                    };
                    req.Headers.Add("X-Forwarded-For", $"203.0.113.{i}");
                    var resp = await client.SendAsync(req);
                    lastStatus = resp.StatusCode;
                }

                Assert.Equal(HttpStatusCode.TooManyRequests, lastStatus);
            }
            finally
            {
                await CleanupDbAsync(connStr);
            }
        }

        [Fact]
        public void StockLockHelper_AggregateQuantities_BlocksIntOverflowAndExcessiveQuantity()
        {
            var overflowEx = Assert.Throws<KhoBackend.Helpers.AppException>(() =>
                KhoBackend.Helpers.StockLockHelper.AggregateQuantitiesByProduct(new[]
                {
                    (1, 1_500_000_000),
                    (1, 1_500_000_000)
                }));
            Assert.Equal(400, overflowEx.StatusCode);

            var minIntEx = Assert.Throws<KhoBackend.Helpers.AppException>(() =>
                KhoBackend.Helpers.StockLockHelper.AggregateQuantitiesByProduct(new[]
                {
                    (1, int.MinValue)
                }));
            Assert.Equal(400, minIntEx.StatusCode);

            var valid = KhoBackend.Helpers.StockLockHelper.AggregateQuantitiesByProduct(new[]
            {
                (2, 10),
                (1, 5),
                (2, -4)
            });
            Assert.Equal(5, valid[1]);
            Assert.Equal(6, valid[2]);
        }

        [Fact]
        public async Task Pr2a_Rbac5Roles_MassAssignmentProtection_AndAdjustBatchConsistency()
        {
            var dbName = $"KhoDb_Pr2a_{Guid.NewGuid():N}"[..22];
            string? connStr = null;
            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, out connStr);
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

                var adminLogin = await client.PostAsJsonAsync("/api/Auth/Login", new
                {
                    email = "sec-admin@kho.test",
                    password = "SecAdmin@2026!"
                });
                Assert.Equal(HttpStatusCode.OK, adminLogin.StatusCode);
                var adminToken = (await adminLogin.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;

                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
                Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/Users", new { name = "Emp", email = "pr2a-emp@kho.test", password = "Password@123", role = "Employee" })).StatusCode);
                Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/Users", new { name = "Sales", email = "pr2a-sales@kho.test", password = "Password@123", role = "SalesStaff" })).StatusCode);
                Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/Users", new { name = "Warehouse", email = "pr2a-wh@kho.test", password = "Password@123", role = "WarehouseStaff" })).StatusCode);

                // Seed category via Admin
                var catResp = await client.PostAsJsonAsync("/api/Categories", new { name = "PR2A Cat", description = "Test" });
                Assert.Equal(HttpStatusCode.Created, catResp.StatusCode);
                var catId = (await catResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

                async Task<string> LoginAsAsync(string email)
                {
                    client.DefaultRequestHeaders.Authorization = null;
                    var resp = await client.PostAsJsonAsync("/api/Auth/Login", new { email, password = "Password@123" });
                    Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
                    return (await resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
                }

                var empToken = await LoginAsAsync("pr2a-emp@kho.test");
                var salesToken = await LoginAsAsync("pr2a-sales@kho.test");
                var whToken = await LoginAsAsync("pr2a-wh@kho.test");

                // 1) Employee blocked (403) on ALL write endpoints across the 7 core controllers
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", empToken);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/Products", new { sku = "E1", name = "X", categoryId = catId, price = 1000, costPrice = 500, stockQuantity = 1 })).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync("/api/Products/1", new { id = 1, sku = "E1", name = "X", categoryId = catId, price = 1000, costPrice = 500, stockQuantity = 1 })).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/Categories", new { name = "Blocked" })).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/Suppliers", new { name = "Blocked", phone = "0901111111" })).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/Customers", new { name = "Blocked", phone = "0901111111" })).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/InventoryTransactions", new { productId = 1, type = "IN", quantity = 1 })).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/InventoryVouchers", new { type = "IN", items = new[] { new { productId = 1, quantity = 1 } } })).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/Orders", new { customerId = 1, orderItems = new[] { new { productId = 1, quantity = 1 } } })).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync("/api/Orders/1/Payment", new { status = "SHIPPED" })).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/Orders/1/payments", new { amount = 1000, paymentMethod = "Cash" })).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/Orders/1/returns", new { reason = "No", items = new[] { new { productId = 1, quantity = 1 } } })).StatusCode);

                // 2) SalesStaff cannot write Products or InventoryVouchers, can create/update Customer, TotalPurchased stays server-controlled (0)
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", salesToken);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/Products", new { sku = "S1", name = "X", categoryId = catId, price = 1000, costPrice = 500, stockQuantity = 1 })).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/InventoryVouchers", new { type = "IN", items = new[] { new { productId = 1, quantity = 1 } } })).StatusCode);

                var custResp = await client.PostAsJsonAsync("/api/Customers", new { name = "Khách VIP Giả", phone = "0902223334", totalPurchased = 99999999m });
                Assert.Equal(HttpStatusCode.Created, custResp.StatusCode);
                var custJson = await custResp.Content.ReadFromJsonAsync<JsonElement>();
                var custId = custJson.GetProperty("id").GetInt32();
                Assert.Equal(0m, custJson.GetProperty("totalPurchased").GetDecimal());

                var updCustResp = await client.PutAsJsonAsync($"/api/Customers/{custId}", new { id = custId, name = "Khách Sửa", phone = "0902223334", totalPurchased = 50000000m });
                Assert.Equal(HttpStatusCode.NoContent, updCustResp.StatusCode);
                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    Assert.Equal(0m, (await db.Customers.AsNoTracking().FirstAsync(c => c.Id == custId)).TotalPurchased);
                }

                // 3) WarehouseStaff cannot create Orders, can create Product (generates OPENING_STOCK tx + batch), cannot overwrite StockQuantity on PUT
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", whToken);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/Orders", new { customerId = custId, orderItems = new[] { new { productId = 1, quantity = 1 } } })).StatusCode);

                var prodResp = await client.PostAsJsonAsync("/api/Products", new
                {
                    sku = "WH-P1",
                    name = "Sản phẩm Thủ kho",
                    categoryId = catId,
                    price = 50000m,
                    costPrice = 30000m,
                    stockQuantity = 10,
                    minStockLevel = 2
                });
                Assert.Equal(HttpStatusCode.Created, prodResp.StatusCode);
                var prodId = (await prodResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

                // Changing StockQuantity directly on PUT -> 400
                var overwriteResp = await client.PutAsJsonAsync($"/api/Products/{prodId}", new
                {
                    id = prodId,
                    sku = "WH-P1",
                    name = "Sản phẩm Thủ kho",
                    categoryId = catId,
                    price = 50000m,
                    costPrice = 30000m,
                    stockQuantity = 999,
                    minStockLevel = 2
                });
                Assert.Equal(HttpStatusCode.BadRequest, overwriteResp.StatusCode);

                // Updating Price/Name while keeping StockQuantity unchanged -> 204
                var okUpdResp = await client.PutAsJsonAsync($"/api/Products/{prodId}", new
                {
                    id = prodId,
                    sku = "WH-P1",
                    name = "Sản phẩm Thủ kho v2",
                    categoryId = catId,
                    price = 55000m,
                    costPrice = 30000m,
                    stockQuantity = 10,
                    minStockLevel = 2
                });
                Assert.Equal(HttpStatusCode.NoContent, okUpdResp.StatusCode);

                // 4) ADJUST voucher with duplicate positive + negative lines (+10, -6 => net +4) must keep Product.StockQuantity == SUM(ProductBatches.Quantity) == 14
                var adjResp = await client.PostAsJsonAsync("/api/InventoryVouchers", new
                {
                    type = "ADJUST",
                    note = "Kiểm kê dương và âm cùng mã",
                    items = new object[]
                    {
                        new { productId = prodId, quantity = 10, unitPrice = 30000, batchNumber = "LOT-POS", expiryDate = "2027-06-01" },
                        new { productId = prodId, quantity = -6, unitPrice = 30000 }
                    }
                });
                Assert.Equal(HttpStatusCode.Created, adjResp.StatusCode);

                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var p = await db.Products.AsNoTracking().FirstAsync(x => x.Id == prodId);
                    var batchSum = await db.ProductBatches.AsNoTracking().Where(b => b.ProductId == prodId).SumAsync(b => b.Quantity);
                    var openingTx = await db.InventoryTransactions.AsNoTracking().FirstOrDefaultAsync(t => t.ProductId == prodId && t.ReferenceType == "OPENING_STOCK");

                    Assert.NotNull(openingTx);
                    Assert.Equal(10, openingTx!.Quantity);
                    Assert.Equal(14, p.StockQuantity);
                    Assert.Equal(14, batchSum);
                }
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
