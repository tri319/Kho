using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Google.Apis.Auth;
using KhoBackend.Data;
using KhoBackend.DTOs.Auth;
using KhoBackend.DTOs.Chat;
using KhoBackend.DTOs.Common;
using KhoBackend.DTOs.Orders;
using KhoBackend.DTOs.Catalog;
using KhoBackend.Helpers;
using KhoBackend.Models;
using KhoBackend.Services.Implementations;
using KhoBackend.Services.Implementations.Copilot;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace KhoBackend.Tests
{
    [Collection("EnvDependentTests")]
    public class ProductionAuditHardeningTests
    {
        private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true
        };

        private static WebApplicationFactory<Program> CreateFactory(
            string dbName,
            string tempRoot,
            out string connStr,
            Action<IServiceCollection>? configureServices = null,
            Dictionary<string, string?>? extraConfig = null)
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("JWT_SECRET_KEY")))
            {
                Environment.SetEnvironmentVariable("JWT_SECRET_KEY", "TestSecretKeyForUnitTestingWhichIsAtLeast32CharsLong!");
            }
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_USER", "aud-admin@kho.test");
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_PASSWORD", "AudAdmin@2026!");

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
                        ["AiSecurity:AnonymizePiiBeforeExternalCall"] = "true"
                    };
                    if (extraConfig != null)
                    {
                        foreach (var kv in extraConfig) dict[kv.Key] = kv.Value;
                    }
                    config.AddInMemoryCollection(dict);
                });
                if (configureServices != null)
                {
                    host.ConfigureServices(configureServices);
                }
            });
        }

        private static async Task CleanupAsync(string? connStr, string tempRoot)
        {
            if (!string.IsNullOrWhiteSpace(connStr))
            {
                await SqlServerTestDb.DropDatabaseForceAsync(connStr);
            }

            try
            {
                if (Directory.Exists(tempRoot))
                {
                    Directory.Delete(tempRoot, recursive: true);
                }
            }
            catch
            {
                // Best-effort cleanup of temp directories
            }
        }

        private static async Task<(string token, UserResponseDto user)> LoginHttpAsync(
            HttpClient client,
            string email,
            string password)
        {
            var resp = await client.PostAsJsonAsync("/api/Auth/Login", new { email, password });
            var body = await resp.Content.ReadAsStringAsync();
            Assert.True(resp.StatusCode == HttpStatusCode.OK, $"Login failed ({resp.StatusCode}): {body}");
            var dto = JsonSerializer.Deserialize<LoginResponseDto>(body, JsonOpts)!;
            Assert.False(string.IsNullOrWhiteSpace(dto.Token));
            return (dto.Token, dto.User);
        }

        private static HttpRequestMessage AuthedJson(HttpMethod method, string url, string token, object? body = null)
        {
            var req = new HttpRequestMessage(method, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (body != null)
            {
                req.Content = JsonContent.Create(body);
            }
            return req;
        }

        // 1. Google OAuth Unregistered / Unverified
        [Fact]
        public async Task Scenario01_GoogleOAuth_UnregisteredOrUnverified_RejectedAndNeverAutoCreatesUsers()
        {
            var dbName = $"KhoDb_Test_Aud01_{Guid.NewGuid():N}"[..24];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoAud01_{Guid.NewGuid():N}");
            string? connStr = null;

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                var stubValidator = new ControllableGoogleAuthState();

                using var factory = CreateFactory(
                    dbName,
                    tempRoot,
                    out connStr,
                    services =>
                    {
                        services.RemoveAll<IAuthService>();
                        services.AddSingleton(stubValidator);
                        services.AddScoped<IAuthService, StubGoogleAuthService>();
                    });

                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    Assert.Equal(1, await db.Users.CountAsync());
                }

                // (a) Unverified Google email -> 401
                stubValidator.NextPayload = new GoogleJsonWebSignature.Payload
                {
                    Email = "aud-admin@kho.test",
                    EmailVerified = false,
                    Name = "Spoofed Google"
                };
                var unverifiedResp = await client.PostAsJsonAsync("/api/Auth/GoogleLogin", new { idToken = "fake-unverified" });
                Assert.Equal(HttpStatusCode.Unauthorized, unverifiedResp.StatusCode);

                // (b) Verified Google email NOT registered in Users -> 403 & no auto-creation
                stubValidator.NextPayload = new GoogleJsonWebSignature.Payload
                {
                    Email = "stranger.oauth@gmail.com",
                    EmailVerified = true,
                    Name = "Stranger"
                };
                var unknownResp = await client.PostAsJsonAsync("/api/Auth/GoogleLogin", new { idToken = "fake-unknown" });
                var unknownBody = await unknownResp.Content.ReadAsStringAsync();
                Assert.Equal(HttpStatusCode.Forbidden, unknownResp.StatusCode);
                Assert.Contains("chưa được cấp quyền", unknownBody);

                // Verify still only 1 user in DB (no Employee user auto-created)
                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    Assert.Equal(1, await db.Users.CountAsync());
                    Assert.False(await db.Users.AnyAsync(u => u.Email == "stranger.oauth@gmail.com"));
                }

                // (c) Real malformed JWT against default AuthService -> 401
                var realConfig = factory.Services.GetRequiredService<IConfiguration>();
                using var realScope = factory.Services.CreateScope();
                var realDb = realScope.ServiceProvider.GetRequiredService<AppDbContext>();
                var realAuth = new AuthService(realDb, realConfig, realScope.ServiceProvider.GetRequiredService<IAuditLogService>());
                var invalidRes = await realAuth.GoogleLoginAsync(new GoogleLoginRequestDto { IdToken = "not.a.jwt" });
                Assert.False(invalidRes.Success);
                Assert.Equal(401, invalidRes.StatusCode);
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        // 2. X-Forwarded-For Spoofing & Account Lockout after 5 wrong passwords
        [Fact]
        public async Task Scenario02_XForwardedForSpoofing_DoesNotBypassRateLimit_And5WrongPasswordsLockAccount()
        {
            var dbName = $"KhoDb_Test_Aud02_{Guid.NewGuid():N}"[..24];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoAud02_{Guid.NewGuid():N}");
            string? connStr = null;

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(
                    dbName,
                    tempRoot,
                    out connStr,
                    services =>
                    {
                        services.AddSingleton<IStartupFilter>(new SimulatedRemoteIpStartupFilter(IPAddress.Parse("198.51.100.77")));
                    });
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

                // (a) 6 login probes changing spoofed X-Forwarded-For each request -> still hits 429 on 6th
                HttpResponseMessage? sixthResp = null;
                for (int i = 1; i <= 6; i++)
                {
                    var req = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/Login")
                    {
                        Content = JsonContent.Create(new { email = $"probe{i}@kho.test", password = "WrongPassword123" })
                    };
                    req.Headers.TryAddWithoutValidation("X-Forwarded-For", $"203.0.113.{i}");
                    var resp = await client.SendAsync(req);
                    if (i <= 5) Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
                    else sixthResp = resp;
                }
                Assert.NotNull(sixthResp);
                Assert.Equal(HttpStatusCode.TooManyRequests, sixthResp!.StatusCode);

                // (b) 5 wrong passwords on the same user lock the account at service/DB level even from different IPs
                await using var db = new SqlServerTestDb();
                try
                {
                    await db.InitializeAsync();
                    var audit = new AuditLogService(db.Context);
                    var auth = new AuthService(db.Context, SqlServerTestDb.CreateTestConfiguration(), audit);
                    await auth.RegisterAsync(new RegisterOrCreateUserDto
                    {
                        Name = "Lock Victim",
                        Email = "victim@kho.test",
                        Password = "StrongPassword@123",
                        Role = "Employee"
                    });

                    for (int attempt = 1; attempt <= 4; attempt++)
                    {
                        var r = await auth.LoginAsync(new LoginRequestDto { Email = "victim@kho.test", Password = "Wrong!" });
                        Assert.Equal(400, r.StatusCode);
                    }

                    var fifth = await auth.LoginAsync(new LoginRequestDto { Email = "victim@kho.test", Password = "Wrong!" });
                    Assert.Equal(429, fifth.StatusCode);
                    Assert.Contains("tạm thời bị khóa", fifth.ErrorMessage);

                    // Even correct password is blocked while locked out
                    var duringLockout = await auth.LoginAsync(new LoginRequestDto
                    {
                        Email = "victim@kho.test",
                        Password = "StrongPassword@123"
                    });
                    Assert.Equal(429, duringLockout.StatusCode);
                }
                finally
                {
                    await db.DisposeAsync();
                }
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        // 3. Last-Admin Protection (No Hardcoded Email)
        [Fact]
        public async Task Scenario03_LastAdminProtection_BlocksLockDemoteOrDeleteLastAdmin_WithoutHardcodedEmail()
        {
            var dbName = $"KhoDb_Test_Aud03_{Guid.NewGuid():N}"[..24];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoAud03_{Guid.NewGuid():N}");
            string? connStr = null;

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(
                    dbName,
                    tempRoot,
                    out connStr,
                    services =>
                    {
                        services.AddSingleton<IStartupFilter>(new SimulatedRemoteIpStartupFilter(IPAddress.Parse("198.51.100.77")));
                    });
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

                var (adminToken, adminUser) = await LoginHttpAsync(client, "aud-admin@kho.test", "AudAdmin@2026!");

                // Self-lock & self-delete & demoting last Admin all blocked
                var selfLockResp = await client.SendAsync(AuthedJson(HttpMethod.Put, $"/api/Users/{adminUser.Id}/status", adminToken, new { isActive = false }));
                Assert.Equal(HttpStatusCode.BadRequest, selfLockResp.StatusCode);

                var demoteLastResp = await client.SendAsync(AuthedJson(HttpMethod.Put, $"/api/Users/{adminUser.Id}/role", adminToken, new { role = "Employee" }));
                Assert.Equal(HttpStatusCode.BadRequest, demoteLastResp.StatusCode);

                var deleteSelfResp = await client.SendAsync(AuthedJson(HttpMethod.Delete, $"/api/Users/{adminUser.Id}", adminToken));
                Assert.Equal(HttpStatusCode.BadRequest, deleteSelfResp.StatusCode);

                // Create a 2nd Admin with arbitrary non-hardcoded email
                var createAdmin2 = await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/Users", adminToken, new
                {
                    name = "Second Admin",
                    email = "arbitrary-boss@company.vn",
                    password = "BossPassword@2026",
                    role = "Admin"
                }));
                Assert.Equal(HttpStatusCode.OK, createAdmin2.StatusCode);

                var (admin2Token, _) = await LoginHttpAsync(client, "arbitrary-boss@company.vn", "BossPassword@2026");

                // 2nd Admin CAN now lock the 1st Admin because 2nd Admin remains active
                var lockFirstResp = await client.SendAsync(AuthedJson(HttpMethod.Put, $"/api/Users/{adminUser.Id}/status", admin2Token, new { isActive = false }));
                Assert.Equal(HttpStatusCode.OK, lockFirstResp.StatusCode);

                // Now 2nd Admin (the new sole active Admin) CANNOT lock or demote itself
                var usersList = await client.SendAsync(AuthedJson(HttpMethod.Get, "/api/Users", admin2Token));
                var users = JsonSerializer.Deserialize<List<UserResponseDto>>(await usersList.Content.ReadAsStringAsync(), JsonOpts)!;
                var admin2Id = users.First(u => u.Email == "arbitrary-boss@company.vn").Id;

                var demoteRemainingResp = await client.SendAsync(AuthedJson(HttpMethod.Put, $"/api/Users/{admin2Id}/role", admin2Token, new { role = "Manager" }));
                Assert.Equal(HttpStatusCode.BadRequest, demoteRemainingResp.StatusCode);
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        // 4. TokenVersion Immediate Revocation & LogoutAll
        [Fact]
        public async Task Scenario04_TokenVersion_LogoutAllAndRoleChange_RevokeOldJwtImmediately()
        {
            var dbName = $"KhoDb_Test_Aud04_{Guid.NewGuid():N}"[..24];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoAud04_{Guid.NewGuid():N}");
            string? connStr = null;

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(
                    dbName,
                    tempRoot,
                    out connStr,
                    services =>
                    {
                        services.AddSingleton<IStartupFilter>(new SimulatedRemoteIpStartupFilter(IPAddress.Parse("198.51.100.77")));
                    });
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

                var (adminToken, _) = await LoginHttpAsync(client, "aud-admin@kho.test", "AudAdmin@2026!");

                // Create a staff user
                var createResp = await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/Users", adminToken, new
                {
                    name = "Session User",
                    email = "session@kho.test",
                    password = "SessionPass@2026",
                    role = "Employee"
                }));
                Assert.Equal(HttpStatusCode.OK, createResp.StatusCode);
                var createdAction = JsonSerializer.Deserialize<UserActionResponseDto>(await createResp.Content.ReadAsStringAsync(), JsonOpts)!;
                var createdUser = createdAction.User;

                var (token1, _) = await LoginHttpAsync(client, "session@kho.test", "SessionPass@2026");

                // Token1 works before logout-all
                var beforeResp = await client.SendAsync(AuthedJson(HttpMethod.Get, "/api/Products", token1));
                Assert.Equal(HttpStatusCode.OK, beforeResp.StatusCode);

                // Logout-all revokes TokenVersion
                var logoutAllResp = await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/Auth/logout-all", token1));
                Assert.Equal(HttpStatusCode.OK, logoutAllResp.StatusCode);

                // Token1 must immediately return 401 Unauthorized
                var afterLogoutResp = await client.SendAsync(AuthedJson(HttpMethod.Get, "/api/Products", token1));
                Assert.Equal(HttpStatusCode.Unauthorized, afterLogoutResp.StatusCode);

                // Fresh login succeeds with Token2; then Admin changes Role -> Token2 immediately revoked (401)
                var (token2, _) = await LoginHttpAsync(client, "session@kho.test", "SessionPass@2026");
                var changeRoleResp = await client.SendAsync(AuthedJson(HttpMethod.Put, $"/api/Users/{createdUser.Id}/role", adminToken, new { role = "WarehouseStaff" }));
                Assert.Equal(HttpStatusCode.OK, changeRoleResp.StatusCode);

                var afterRoleChangeResp = await client.SendAsync(AuthedJson(HttpMethod.Get, "/api/Products", token2));
                Assert.Equal(HttpStatusCode.Unauthorized, afterRoleChangeResp.StatusCode);
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        // 5. File Upload Security (Magic Bytes, SVG XSS, >5MB)
        [Fact]
        public async Task Scenario05_FileUpload_RejectsOversizedSpoofedMagicBytesAndSvgXss_AcceptsValidPng()
        {
            var dbName = $"KhoDb_Test_Aud05_{Guid.NewGuid():N}"[..24];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoAud05_{Guid.NewGuid():N}");
            string? connStr = null;

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(
                    dbName,
                    tempRoot,
                    out connStr,
                    services =>
                    {
                        services.AddSingleton<IStartupFilter>(new SimulatedRemoteIpStartupFilter(IPAddress.Parse("198.51.100.77")));
                    });
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

                var (adminToken, _) = await LoginHttpAsync(client, "aud-admin@kho.test", "AudAdmin@2026!");

                static HttpRequestMessage BuildUpload(string token, string fileName, byte[] bytes, string contentType)
                {
                    var req = new HttpRequestMessage(HttpMethod.Post, "/api/Upload?folder=products");
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                    var form = new MultipartFormDataContent();
                    var fileContent = new ByteArrayContent(bytes);
                    fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
                    form.Add(fileContent, "file", fileName);
                    req.Content = form;
                    return req;
                }

                // 1. Valid PNG Magic Bytes + IHDR (100x100 px)
                var validPngBytes = new byte[]
                {
                    0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
                    0x00, 0x00, 0x00, 0x0D,
                    (byte)'I', (byte)'H', (byte)'D', (byte)'R',
                    0x00, 0x00, 0x00, 0x64,
                    0x00, 0x00, 0x00, 0x64,
                    0x08, 0x06, 0x00, 0x00, 0x00
                };
                var validResp = await client.SendAsync(BuildUpload(adminToken, "photo.png", validPngBytes, "image/png"));
                Assert.Equal(HttpStatusCode.OK, validResp.StatusCode);

                // 2. Spoofed .png containing SVG/HTML XSS script
                var xssBytes = Encoding.UTF8.GetBytes("<svg onload=\"alert(1)\"><script>alert(1)</script></svg>");
                var spoofedResp = await client.SendAsync(BuildUpload(adminToken, "evil.png", xssBytes, "image/png"));
                Assert.Equal(HttpStatusCode.BadRequest, spoofedResp.StatusCode);

                // 3. Disallowed .svg extension
                var svgResp = await client.SendAsync(BuildUpload(adminToken, "vector.svg", xssBytes, "image/svg+xml"));
                Assert.Equal(HttpStatusCode.BadRequest, svgResp.StatusCode);

                // 4. Oversized > 5MB file with PNG header
                var oversized = new byte[5 * 1024 * 1024 + 64];
                Array.Copy(validPngBytes, oversized, validPngBytes.Length);
                var largeResp = await client.SendAsync(BuildUpload(adminToken, "huge.png", oversized, "image/png"));
                Assert.Equal(HttpStatusCode.BadRequest, largeResp.StatusCode);
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        // 6. Global Exception Sanitization (Production) & /health/ready Pending Migrations Check
        [Fact]
        public async Task Scenario06_GlobalExceptionSanitizedInProduction_AndHealthReadyFailsWhenMigrationsPending()
        {
            var dbName = $"KhoDb_Test_Aud06_{Guid.NewGuid():N}"[..24];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoAud06_{Guid.NewGuid():N}");
            string? connStr = null;

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(
                    dbName,
                    tempRoot,
                    out connStr,
                    services =>
                    {
                        services.RemoveAll<IProductService>();
                        services.AddScoped<IProductService, ThrowingProductService>();
                    });

                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var (adminToken, _) = await LoginHttpAsync(client, "aud-admin@kho.test", "AudAdmin@2026!");

                // Unhandled exception in Production MUST hide secret/stack trace and return correlationId
                var errResp = await client.SendAsync(AuthedJson(HttpMethod.Get, "/api/Products", adminToken));
                var errBody = await errResp.Content.ReadAsStringAsync();
                Assert.Equal(HttpStatusCode.InternalServerError, errResp.StatusCode);
                Assert.Contains("correlationId", errBody, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("INTERNAL_DB_SECRET", errBody, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("ThrowingProductService", errBody, StringComparison.OrdinalIgnoreCase);

                // /health/ready succeeds when migrations are up to date
                var readyOkResp = await client.GetAsync("/health/ready");
                Assert.Equal(HttpStatusCode.OK, readyOkResp.StatusCode);

                // Simulate a pending migration by deleting the latest row from __EFMigrationsHistory
                await using (var sqlConn = new SqlConnection(connStr))
                {
                    await sqlConn.OpenAsync();
                    await using var cmd = new SqlCommand(
                        "WITH Latest AS (SELECT TOP (1) MigrationId FROM [__EFMigrationsHistory] ORDER BY MigrationId DESC) DELETE FROM Latest;",
                        sqlConn);
                    var affected = await cmd.ExecuteNonQueryAsync();
                    Assert.Equal(1, affected);
                }

                // /health/ready must now fail with 503 Service Unavailable
                var readyFailResp = await client.GetAsync("/health/ready");
                var readyFailBody = await readyFailResp.Content.ReadAsStringAsync();
                Assert.Equal(HttpStatusCode.ServiceUnavailable, readyFailResp.StatusCode);
                Assert.Contains("PendingMigrations", readyFailBody);
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        // 7. Payment Ledger (OrderPayments): Partial Accumulates, Overpay Blocked, Staff Negative Blocked, Manual Override Blocked
        [Fact]
        public async Task Scenario07_OrderPaymentLedger_Accumulates_ForbidsOverpay_ForbidsManualOverride_AndRestrictsRefunds()
        {
            var dbName = $"KhoDb_Test_Aud07_{Guid.NewGuid():N}"[..24];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoAud07_{Guid.NewGuid():N}");
            string? connStr = null;

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(
                    dbName,
                    tempRoot,
                    out connStr,
                    services =>
                    {
                        services.AddSingleton<IStartupFilter>(new SimulatedRemoteIpStartupFilter(IPAddress.Parse("198.51.100.77")));
                    });
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

                var (adminToken, _) = await LoginHttpAsync(client, "aud-admin@kho.test", "AudAdmin@2026!");

                // Create SalesStaff user
                var staffResp = await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/Users", adminToken, new
                {
                    name = "Sales Ledger",
                    email = "sales.ledger@kho.test",
                    password = "SalesPass@2026",
                    role = "SalesStaff"
                }));
                Assert.Equal(HttpStatusCode.OK, staffResp.StatusCode);
                var (staffToken, _) = await LoginHttpAsync(client, "sales.ledger@kho.test", "SalesPass@2026");

                // Seed category, product, customer in SQL Server
                int customerId;
                int productId;
                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var cat = new Category { Name = "LedgerCat", Description = "Test" };
                    var cust = new Customer { Name = "Khách Sổ Cái", Phone = "0911222333", Address = "HN" };
                    db.Categories.Add(cat);
                    db.Customers.Add(cust);
                    await db.SaveChangesAsync();

                    var prod = new Product
                    {
                        Sku = "LEDGER-01",
                        Name = "Máy Ledger",
                        CategoryId = cat.Id,
                        Price = 100000m,
                        CostPrice = 70000m,
                        StockQuantity = 10,
                        MinStockLevel = 1
                    };
                    db.Products.Add(prod);
                    await db.SaveChangesAsync();
                    customerId = cust.Id;
                    productId = prod.Id;
                }

                // Create PENDING order total 100,000, paid 0
                var orderResp = await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/Orders", staffToken, new
                {
                    customerId,
                    status = "PENDING",
                    paidAmount = 0,
                    orderItems = new[] { new { productId, quantity = 1, price = 100000 } }
                }));
                Assert.Equal(HttpStatusCode.Created, orderResp.StatusCode);
                var orderDto = JsonSerializer.Deserialize<OrderDto>(await orderResp.Content.ReadAsStringAsync(), JsonOpts)!;

                // Record 2 partial payments -> sum 100,000
                var p1Resp = await client.SendAsync(AuthedJson(HttpMethod.Post, $"/api/Orders/{orderDto.Id}/payments", staffToken, new
                {
                    amount = 40000,
                    paymentMethod = "Cash",
                    note = "Đợt 1"
                }));
                Assert.Equal(HttpStatusCode.Created, p1Resp.StatusCode);

                var p2Resp = await client.SendAsync(AuthedJson(HttpMethod.Post, $"/api/Orders/{orderDto.Id}/payments", staffToken, new
                {
                    amount = 60000,
                    paymentMethod = "BankTransfer",
                    referenceCode = "VCB12345",
                    note = "Đợt 2"
                }));
                Assert.Equal(HttpStatusCode.Created, p2Resp.StatusCode);

                // Overpay blocked -> 400
                var overpayResp = await client.SendAsync(AuthedJson(HttpMethod.Post, $"/api/Orders/{orderDto.Id}/payments", staffToken, new
                {
                    amount = 1000,
                    paymentMethod = "Cash"
                }));
                Assert.Equal(HttpStatusCode.BadRequest, overpayResp.StatusCode);

                // SalesStaff negative refund adjustment blocked -> 403
                var staffRefundResp = await client.SendAsync(AuthedJson(HttpMethod.Post, $"/api/Orders/{orderDto.Id}/payments", staffToken, new
                {
                    amount = -10000,
                    paymentMethod = "Cash",
                    note = "Thu nhầm"
                }));
                Assert.Equal(HttpStatusCode.Forbidden, staffRefundResp.StatusCode);

                // Manual PaidAmount override via PUT /Payment blocked -> 400
                var manualOverrideResp = await client.SendAsync(AuthedJson(HttpMethod.Put, $"/api/Orders/{orderDto.Id}/Payment", adminToken, new
                {
                    paidAmount = 10000,
                    status = "PROCESSING"
                }));
                Assert.Equal(HttpStatusCode.BadRequest, manualOverrideResp.StatusCode);

                // Verify ledger sum & order.PaidAmount match 100,000
                var ledgerResp = await client.SendAsync(AuthedJson(HttpMethod.Get, $"/api/Orders/{orderDto.Id}/payments", staffToken));
                Assert.Equal(HttpStatusCode.OK, ledgerResp.StatusCode);
                var ledger = JsonSerializer.Deserialize<List<OrderPaymentDto>>(await ledgerResp.Content.ReadAsStringAsync(), JsonOpts)!;
                Assert.Equal(2, ledger.Count);
                Assert.Equal(100000m, ledger.Sum(p => p.Amount));

                var refreshedOrderResp = await client.SendAsync(AuthedJson(HttpMethod.Get, $"/api/Orders/{orderDto.Id}", staffToken));
                var refreshedOrder = JsonSerializer.Deserialize<OrderDto>(await refreshedOrderResp.Content.ReadAsStringAsync(), JsonOpts)!;
                Assert.Equal(100000m, refreshedOrder.PaidAmount);
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        // 8. Order State Machine & Expired PENDING Hold Auto-Release Worker
        [Fact]
        public async Task Scenario08_OrderStateMachine_ForbidsInvalidTransitions_AndWorkerReleasesExpiredPendingHolds()
        {
            var dbName = $"KhoDb_Test_Aud08_{Guid.NewGuid():N}"[..24];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoAud08_{Guid.NewGuid():N}");
            string? connStr = null;

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(
                    dbName,
                    tempRoot,
                    out connStr,
                    services =>
                    {
                        services.AddSingleton<IStartupFilter>(new SimulatedRemoteIpStartupFilter(IPAddress.Parse("198.51.100.77")));
                    });
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

                var (adminToken, _) = await LoginHttpAsync(client, "aud-admin@kho.test", "AudAdmin@2026!");
                await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/Users", adminToken, new
                {
                    name = "Staff State",
                    email = "staff.state@kho.test",
                    password = "StatePass@2026",
                    role = "SalesStaff"
                }));
                var (staffToken, _) = await LoginHttpAsync(client, "staff.state@kho.test", "StatePass@2026");

                int customerId;
                int productId;
                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var cat = new Category { Name = "StateCat", Description = "Test" };
                    var cust = new Customer { Name = "Khách State", Phone = "0933444555", Address = "SG" };
                    db.Categories.Add(cat);
                    db.Customers.Add(cust);
                    await db.SaveChangesAsync();

                    var prod = new Product
                    {
                        Sku = "STATE-01",
                        Name = "Máy State Machine",
                        CategoryId = cat.Id,
                        Price = 50000m,
                        CostPrice = 30000m,
                        StockQuantity = 10,
                        MinStockLevel = 1
                    };
                    db.Products.Add(prod);
                    await db.SaveChangesAsync();
                    customerId = cust.Id;
                    productId = prod.Id;
                }

                // Order 1: test strict forward -> completed -> backward forbidden
                var o1Resp = await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/Orders", staffToken, new
                {
                    customerId,
                    status = "PENDING",
                    paidAmount = 50000,
                    orderItems = new[] { new { productId, quantity = 2, price = 50000 } }
                }));
                var o1 = JsonSerializer.Deserialize<OrderDto>(await o1Resp.Content.ReadAsStringAsync(), JsonOpts)!;

                Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(AuthedJson(HttpMethod.Put, $"/api/Orders/{o1.Id}/Payment", staffToken, new { status = "SHIPPED" }))).StatusCode);

                // Non-Admin cancelling SHIPPED -> 403
                var staffCancelShipped = await client.SendAsync(AuthedJson(HttpMethod.Put, $"/api/Orders/{o1.Id}/Payment", staffToken, new { status = "CANCELLED" }));
                Assert.Equal(HttpStatusCode.Forbidden, staffCancelShipped.StatusCode);

                Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(AuthedJson(HttpMethod.Put, $"/api/Orders/{o1.Id}/Payment", staffToken, new { status = "COMPLETED" }))).StatusCode);

                // COMPLETED -> PENDING backward forbidden (400)
                var backResp = await client.SendAsync(AuthedJson(HttpMethod.Put, $"/api/Orders/{o1.Id}/Payment", adminToken, new { status = "PENDING" }));
                Assert.Equal(HttpStatusCode.BadRequest, backResp.StatusCode);

                // Order 2: unpaid PENDING hold expired -> stock is 8 - 3 = 5, worker releases back to 8 & creates EXPIRED_HOLD tx
                var o2Resp = await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/Orders", staffToken, new
                {
                    customerId,
                    status = "PENDING",
                    paidAmount = 0,
                    orderItems = new[] { new { productId, quantity = 3, price = 50000 } }
                }));
                var o2 = JsonSerializer.Deserialize<OrderDto>(await o2Resp.Content.ReadAsStringAsync(), JsonOpts)!;
                Assert.NotNull(o2.HoldExpiresAt);

                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var orderEntity = await db.Orders.FindAsync(o2.Id);
                    orderEntity!.HoldExpiresAt = DateTime.UtcNow.AddHours(-1);
                    await db.SaveChangesAsync();

                    var prodBefore = await db.Products.AsNoTracking().FirstAsync(p => p.Id == productId);
                    Assert.Equal(5, prodBefore.StockQuantity);
                }

                var worker = factory.Services.GetServices<IHostedService>()
                    .OfType<ExpiredOrderHoldReleaseWorker>()
                    .First();
                var releasedCount = await worker.ReleaseExpiredHoldsAsync(CancellationToken.None);
                Assert.Equal(1, releasedCount);

                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var releasedOrder = await db.Orders.AsNoTracking().FirstAsync(o => o.Id == o2.Id);
                    var restoredProduct = await db.Products.AsNoTracking().FirstAsync(p => p.Id == productId);
                    var expiredTx = await db.InventoryTransactions.AsNoTracking()
                        .FirstOrDefaultAsync(t => t.ReferenceId == o2.Id && t.ReferenceType == "EXPIRED_HOLD");

                    Assert.Equal("CANCELLED", releasedOrder.Status);
                    Assert.Equal(8, restoredProduct.StockQuantity);
                    Assert.NotNull(expiredTx);
                }
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        // 9. RBAC Reports & Copilot Financial / Security Audit Access Control
        [Fact]
        public async Task Scenario09_Rbac_BlocksNonPrivilegedOnReportsAndCopilotFinancialModules_AllowsManagerAndAdmin()
        {
            var dbName = $"KhoDb_Test_Aud09_{Guid.NewGuid():N}"[..24];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoAud09_{Guid.NewGuid():N}");
            string? connStr = null;

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                var gateway = new CapturingLlmGateway();

                using var factory = CreateFactory(
                    dbName,
                    tempRoot,
                    out connStr,
                    services =>
                    {
                        services.RemoveAll<ILlmGatewayService>();
                        services.AddSingleton<ILlmGatewayService>(gateway);
                    });

                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var (adminToken, _) = await LoginHttpAsync(client, "aud-admin@kho.test", "AudAdmin@2026!");

                await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/Users", adminToken, new
                {
                    name = "Sales Rep",
                    email = "sales.rbac@kho.test",
                    password = "RbacPass@2026",
                    role = "SalesStaff"
                }));
                await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/Users", adminToken, new
                {
                    name = "Manager Rep",
                    email = "manager.rbac@kho.test",
                    password = "RbacPass@2026",
                    role = "Manager"
                }));

                var (salesToken, _) = await LoginHttpAsync(client, "sales.rbac@kho.test", "RbacPass@2026");
                var (managerToken, _) = await LoginHttpAsync(client, "manager.rbac@kho.test", "RbacPass@2026");

                // SalesStaff blocked on Reports/Overview and Copilot reports + security_audit
                Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(AuthedJson(HttpMethod.Get, "/api/Reports/Overview", salesToken))).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/chat/copilot", salesToken, new { module = "reports", taskType = "overview" }))).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/chat/copilot", salesToken, new { module = "security_audit", taskType = "overview" }))).StatusCode);

                // Manager allowed on Reports/Overview & Copilot reports, still blocked on Admin-only security_audit
                Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(AuthedJson(HttpMethod.Get, "/api/Reports/Overview", managerToken))).StatusCode);
                Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/chat/copilot", managerToken, new { module = "reports", taskType = "overview" }))).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/chat/copilot", managerToken, new { module = "security_audit", taskType = "overview" }))).StatusCode);

                // Admin allowed on security_audit
                Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/chat/copilot", adminToken, new { module = "security_audit", taskType = "overview" }))).StatusCode);
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        // 10. PII Masking Before External AI Calls & Zero LOWER() Table Scans in SQL Queries
        [Fact]
        public async Task Scenario10_PiiMaskingBeforeAiCalls_AndPagedSqlQueriesAvoidLowerFunctionScan()
        {
            var dbName = $"KhoDb_Test_Aud10_{Guid.NewGuid():N}"[..24];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoAud10_{Guid.NewGuid():N}");
            string? connStr = null;

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                var gateway = new CapturingLlmGateway();
                var sqlCapture = new SqlCommandCaptureInterceptor();

                using var factory = CreateFactory(
                    dbName,
                    tempRoot,
                    out connStr,
                    services =>
                    {
                        services.RemoveAll<ILlmGatewayService>();
                        services.AddSingleton<ILlmGatewayService>(gateway);
                        services.RemoveAll<DbContextOptions<AppDbContext>>();
                        services.RemoveAll<AppDbContext>();
                        var capturedConn = SqlServerTestDb.BuildTestConnectionString(dbName);
                        services.AddDbContext<AppDbContext>(opt =>
                            opt.UseSqlServer(capturedConn)
                               .AddInterceptors(sqlCapture));
                    });

                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var (adminToken, _) = await LoginHttpAsync(client, "aud-admin@kho.test", "AudAdmin@2026!");

                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var cust = new Customer
                    {
                        Name = "Công Ty PII Test",
                        Phone = "0987654321",
                        Email = "secret.client@company.vn",
                        Address = "123 Đường Bảo Mật",
                        TotalPurchased = 5000000m
                    };
                    db.Customers.Add(cust);
                    await db.SaveChangesAsync();
                }

                // Trigger Copilot customers module & verify raw phone/email never reach external LLM prompt
                var copilotResp = await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/chat/copilot", adminToken, new
                {
                    module = "customers",
                    taskType = "overview",
                    customPrompt = "Liên hệ khách hàng 0987654321 hoặc secret.client@company.vn"
                }));
                Assert.Equal(HttpStatusCode.OK, copilotResp.StatusCode);

                Assert.NotNull(gateway.LastUserPrompt);
                Assert.DoesNotContain("0987654321", gateway.LastUserPrompt);
                Assert.DoesNotContain("secret.client@company.vn", gateway.LastUserPrompt);
                Assert.Contains("098***321", gateway.LastUserPrompt);
                Assert.Contains("se***@company.vn", gateway.LastUserPrompt);

                // Clear captured SQL, run paged searches across modules, assert ZERO LOWER( calls
                sqlCapture.Reset();

                Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(AuthedJson(HttpMethod.Get, "/api/Products/paged?page=1&pageSize=10&search=SKU", adminToken))).StatusCode);
                Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(AuthedJson(HttpMethod.Get, "/api/Orders/paged?page=1&pageSize=10&search=Khach", adminToken))).StatusCode);
                Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(AuthedJson(HttpMethod.Get, "/api/Customers/paged?page=1&pageSize=10&search=0987", adminToken))).StatusCode);
                Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(AuthedJson(HttpMethod.Get, "/api/Suppliers/paged?page=1&pageSize=10&search=NCC", adminToken))).StatusCode);
                Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(AuthedJson(HttpMethod.Get, "/api/AuditLogs/paged?page=1&pageSize=10&search=Admin", adminToken))).StatusCode);

                var queries = sqlCapture.Snapshot();
                Assert.NotEmpty(queries);
                Assert.DoesNotContain(queries, sql => sql.Contains("LOWER(", StringComparison.OrdinalIgnoreCase));
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        private sealed class ControllableGoogleAuthState
        {
            public GoogleJsonWebSignature.Payload? NextPayload { get; set; }
        }

        private sealed class StubGoogleAuthService : AuthService
        {
            private readonly ControllableGoogleAuthState _state;

            public StubGoogleAuthService(
                AppDbContext context,
                IConfiguration config,
                IAuditLogService auditLogService,
                IMemoryCache memoryCache,
                ILogger<AuthService> logger,
                ControllableGoogleAuthState state)
                : base(context, config, auditLogService, memoryCache, logger)
            {
                _state = state;
            }

            protected override Task<GoogleJsonWebSignature.Payload> VerifyGoogleTokenAsync(
                string idToken,
                GoogleJsonWebSignature.ValidationSettings settings)
            {
                return Task.FromResult(_state.NextPayload ?? new GoogleJsonWebSignature.Payload());
            }
        }

        private sealed class ThrowingProductService : IProductService
        {
            public Task<List<ProductDto>> GetAllAsync()
                => throw new InvalidOperationException("INTERNAL_DB_SECRET=SuperSecretPassword123!");

            public Task<List<ProductDto>> GetAllAsync(ProductFilterQueryDto? filter)
                => throw new InvalidOperationException("INTERNAL_DB_SECRET=SuperSecretPassword123!");

            public Task<PagedResultDto<ProductDto>> GetPagedAsync(ProductPagedQueryDto query)
                => throw new InvalidOperationException("INTERNAL_DB_SECRET=SuperSecretPassword123!");

            public Task<ServiceResult<ProductDto>> GetByIdAsync(int id)
                => throw new NotImplementedException();

            public Task<ServiceResult<List<ProductBatchDto>>> GetBatchesAsync(int productId)
                => throw new NotImplementedException();

            public Task<ServiceResult<ProductDto>> CreateAsync(CreateProductDto request, string actorEmail, string actorName)
                => throw new NotImplementedException();

            public Task<ServiceResult> UpdateAsync(int id, UpdateProductDto request, string actorEmail, string actorName)
                => throw new NotImplementedException();

            public Task<ServiceResult> DeleteAsync(int id, string actorEmail, string actorName)
                => throw new NotImplementedException();
        }

        private sealed class CapturingLlmGateway : ILlmGatewayService
        {
            public string? LastUserPrompt { get; private set; }

            public Task<AiApiConfig> GetOrCreateConfigAsync() => Task.FromResult(new AiApiConfig());

            public AiConfigSecretStatus GetSecretStatus(AiApiConfig cfg) => new()
            {
                HasApiKey = !string.IsNullOrWhiteSpace(cfg.ApiKey),
                MaskedApiKey = "mock***key"
            };

            public string ProtectApiKey(string? plainKey) => plainKey ?? string.Empty;

            public Task<ServiceResult<TestAiConnectionResponseDto>> TestConnectionAsync(
                TestAiConnectionRequestDto? request,
                AiApiConfig config,
                CancellationToken cancellationToken = default)
                => Task.FromResult(ServiceResult<TestAiConnectionResponseDto>.Ok(new TestAiConnectionResponseDto
                {
                    Ok = true,
                    Message = "Mock OK"
                }));

            public Task<LlmGatewayResult> GenerateAsync(
                string systemInstruction,
                string userPrompt,
                int maxOutputTokens = 1400,
                CancellationToken cancellationToken = default)
                => GenerateAsync(systemInstruction, null, userPrompt, maxOutputTokens, cancellationToken);

            public Task<LlmGatewayResult> GenerateAsync(
                string systemInstruction,
                IReadOnlyList<ChatHistoryItemDto>? history,
                string userPrompt,
                int maxOutputTokens = 1400,
                CancellationToken cancellationToken = default)
            {
                LastUserPrompt = userPrompt;
                return Task.FromResult(new LlmGatewayResult
                {
                    Success = true,
                    Content = "Phân tích test hợp lệ.",
                    ModelUsed = "test-mock-model"
                });
            }
        }

        private sealed class SqlCommandCaptureInterceptor : DbCommandInterceptor
        {
            private readonly object _lock = new();
            private readonly List<string> _commands = new();

            public void Reset()
            {
                lock (_lock) _commands.Clear();
            }

            public List<string> Snapshot()
            {
                lock (_lock) return new List<string>(_commands);
            }

            public override InterceptionResult<DbDataReader> ReaderExecuting(
                DbCommand command,
                CommandEventData eventData,
                InterceptionResult<DbDataReader> result)
            {
                Record(command);
                return base.ReaderExecuting(command, eventData, result);
            }

            public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
                DbCommand command,
                CommandEventData eventData,
                InterceptionResult<DbDataReader> result,
                CancellationToken cancellationToken = default)
            {
                Record(command);
                return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
            }

            private void Record(DbCommand command)
            {
                if (!string.IsNullOrWhiteSpace(command.CommandText))
                {
                    lock (_lock) _commands.Add(command.CommandText);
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
    }
}
