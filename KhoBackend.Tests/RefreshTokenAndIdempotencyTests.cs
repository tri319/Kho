using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using KhoBackend.Data;
using KhoBackend.DTOs.Auth;
using KhoBackend.DTOs.Inventory;
using KhoBackend.DTOs.Orders;
using KhoBackend.Helpers;
using KhoBackend.Models;
using KhoBackend.Services.Implementations;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KhoBackend.Tests
{
    [Collection("EnvDependentTests")]
    public class RefreshTokenAndIdempotencyTests
    {
        private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true
        };

        private static WebApplicationFactory<Program> CreateFactory(
            string dbName,
            string tempRoot,
            out string connStr)
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("JWT_SECRET_KEY")))
            {
                Environment.SetEnvironmentVariable("JWT_SECRET_KEY", "TestSecretKeyForUnitTestingWhichIsAtLeast32CharsLong!");
            }
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_USER", "rt-admin@kho.test");
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_PASSWORD", "RtAdmin@2026!");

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
                    config.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:DefaultConnection"] = capturedConnStr,
                        ["SeedDemoData"] = "false",
                        ["Jwt:Issuer"] = "KhoAppBackend",
                        ["Jwt:Audience"] = "KhoAppClients",
                        ["Jwt:ExpiryMinutes"] = "30",
                        ["Jwt:RefreshExpiryDays"] = "14",
                        ["DataProtection:KeysDirectory"] = Path.Combine(tempRoot, "keys"),
                        ["Logging:RollingFile:Directory"] = Path.Combine(tempRoot, "logs")
                    });
                });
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
                if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
            }
            catch { }
        }

        private static async Task<LoginResponseDto> LoginAsync(
            HttpClient client,
            string email,
            string password,
            string userAgent = "KhoTestClient/1.0")
        {
            var req = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/Login")
            {
                Content = JsonContent.Create(new { email, password })
            };
            req.Headers.TryAddWithoutValidation("User-Agent", userAgent);
            var resp = await client.SendAsync(req);
            var body = await resp.Content.ReadAsStringAsync();
            Assert.True(resp.StatusCode == HttpStatusCode.OK, $"Login failed ({resp.StatusCode}): {body}");
            return JsonSerializer.Deserialize<LoginResponseDto>(body, JsonOpts)!;
        }

        private static HttpRequestMessage AuthedJson(
            HttpMethod method,
            string url,
            string token,
            object? body = null,
            string? idempotencyKey = null)
        {
            var req = new HttpRequestMessage(method, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (!string.IsNullOrEmpty(idempotencyKey))
            {
                req.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
            }
            if (body != null)
            {
                req.Content = JsonContent.Create(body);
            }
            return req;
        }

        [Fact]
        public async Task Login_IssuesHashedRefreshToken_AndRotationReplacesOldToken()
        {
            var dbName = $"KhoDb_Test_RT01_{Guid.NewGuid():N}"[..24];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoRt01_{Guid.NewGuid():N}");
            string? connStr = null;

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, tempRoot, out connStr);
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

                var loginResp = await client.PostAsJsonAsync("/api/Auth/Login", new
                {
                    email = "rt-admin@kho.test",
                    password = "RtAdmin@2026!"
                });
                Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
                Assert.True(loginResp.Headers.TryGetValues("Set-Cookie", out var setCookies));
                Assert.Contains(setCookies, c => c.Contains("kho_jwt=") && c.Contains("httponly", StringComparison.OrdinalIgnoreCase));
                Assert.Contains(setCookies, c => c.Contains("kho_refresh=") && c.Contains("httponly", StringComparison.OrdinalIgnoreCase));

                var loginDto = JsonSerializer.Deserialize<LoginResponseDto>(await loginResp.Content.ReadAsStringAsync(), JsonOpts)!;
                Assert.False(string.IsNullOrWhiteSpace(loginDto.Token));
                Assert.False(string.IsNullOrWhiteSpace(loginDto.RefreshToken));
                Assert.NotNull(loginDto.AccessTokenExpiresAt);

                var expectedHash1 = AuthService.HashRefreshToken(loginDto.RefreshToken!);
                string familyId;

                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var stored = await db.RefreshTokens.AsNoTracking().SingleAsync();
                    Assert.Equal(expectedHash1, stored.TokenHash);
                    Assert.NotEqual(loginDto.RefreshToken, stored.TokenHash);
                    Assert.Null(stored.RevokedAtUtc);
                    familyId = stored.FamilyId;
                }

                // Rotate via POST /api/Auth/refresh
                var refreshResp = await client.PostAsJsonAsync("/api/Auth/refresh", new
                {
                    refreshToken = loginDto.RefreshToken
                });
                Assert.Equal(HttpStatusCode.OK, refreshResp.StatusCode);
                var refreshDto = JsonSerializer.Deserialize<LoginResponseDto>(await refreshResp.Content.ReadAsStringAsync(), JsonOpts)!;
                Assert.False(string.IsNullOrWhiteSpace(refreshDto.RefreshToken));
                Assert.NotEqual(loginDto.RefreshToken, refreshDto.RefreshToken);

                var expectedHash2 = AuthService.HashRefreshToken(refreshDto.RefreshToken!);
                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var rows = await db.RefreshTokens.AsNoTracking().OrderBy(r => r.Id).ToListAsync();
                    Assert.Equal(2, rows.Count);
                    Assert.Equal("Rotated", rows[0].RevokeReason);
                    Assert.NotNull(rows[0].RevokedAtUtc);
                    Assert.Equal(expectedHash2, rows[0].ReplacedByTokenHash);

                    Assert.Equal(familyId, rows[1].FamilyId);
                    Assert.Equal(expectedHash2, rows[1].TokenHash);
                    Assert.Null(rows[1].RevokedAtUtc);
                }
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        [Fact]
        public async Task Refresh_TokenReuseDetection_RevokesEntireFamily_BumpsTokenVersion_AndLogsAudit()
        {
            var dbName = $"KhoDb_Test_RT02_{Guid.NewGuid():N}"[..24];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoRt02_{Guid.NewGuid():N}");
            string? connStr = null;

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, tempRoot, out connStr);
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

                var login1 = await LoginAsync(client, "rt-admin@kho.test", "RtAdmin@2026!");
                var rt1 = login1.RefreshToken!;

                // Legitimate client rotates rt1 -> rt2
                var rotResp = await client.PostAsJsonAsync("/api/Auth/refresh", new { refreshToken = rt1 });
                Assert.Equal(HttpStatusCode.OK, rotResp.StatusCode);
                var login2 = JsonSerializer.Deserialize<LoginResponseDto>(await rotResp.Content.ReadAsStringAsync(), JsonOpts)!;
                var rt2 = login2.RefreshToken!;
                var access2 = login2.Token;

                // Ensure access2 currently works before theft replay
                Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(AuthedJson(HttpMethod.Get, "/api/Products", access2))).StatusCode);

                // Attacker replays revoked rt1 -> Reuse Detection triggers!
                var replayResp = await client.PostAsJsonAsync("/api/Auth/refresh", new { refreshToken = rt1 });
                Assert.Equal(HttpStatusCode.Unauthorized, replayResp.StatusCode);

                // Legitimate rt2 MUST now ALSO be revoked!
                var rt2RetryResp = await client.PostAsJsonAsync("/api/Auth/refresh", new { refreshToken = rt2 });
                Assert.Equal(HttpStatusCode.Unauthorized, rt2RetryResp.StatusCode);

                // Previous Access Token access2 MUST immediately fail (401) due to TokenVersion++ & cache eviction
                var afterReuseProductsResp = await client.SendAsync(AuthedJson(HttpMethod.Get, "/api/Products", access2));
                Assert.Equal(HttpStatusCode.Unauthorized, afterReuseProductsResp.StatusCode);

                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var familyRows = await db.RefreshTokens.AsNoTracking().ToListAsync();
                    Assert.All(familyRows, r => Assert.NotNull(r.RevokedAtUtc));
                    Assert.Contains(familyRows, r => r.RevokeReason == "ReuseDetected");

                    var audit = await db.AuditLogs.AsNoTracking()
                        .FirstOrDefaultAsync(a => a.Action == "TOKEN_REUSE_DETECTED");
                    Assert.NotNull(audit);
                }
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        [Fact]
        public async Task Sessions_GetAndDeleteSingleSession_RevokesOnlyTargetDevice()
        {
            var dbName = $"KhoDb_Test_RT03_{Guid.NewGuid():N}"[..24];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoRt03_{Guid.NewGuid():N}");
            string? connStr = null;

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, tempRoot, out connStr);
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

                var deviceA = await LoginAsync(client, "rt-admin@kho.test", "RtAdmin@2026!", "Android-Pixel9");
                var deviceB = await LoginAsync(client, "rt-admin@kho.test", "RtAdmin@2026!", "Chrome-Windows");

                // Also create another user to verify IDOR cannot revoke admin session
                await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/Users", deviceA.Token, new
                {
                    name = "Other Staff",
                    email = "other@kho.test",
                    password = "OtherPass@2026",
                    role = "Employee"
                }));
                var otherLogin = await LoginAsync(client, "other@kho.test", "OtherPass@2026", "OtherDevice");

                // Admin lists active sessions
                var sessionsReq = AuthedJson(HttpMethod.Get, "/api/Auth/sessions", deviceB.Token);
                sessionsReq.Headers.TryAddWithoutValidation("X-Refresh-Token", deviceB.RefreshToken!);
                var sessionsResp = await client.SendAsync(sessionsReq);
                Assert.Equal(HttpStatusCode.OK, sessionsResp.StatusCode);

                var sessions = JsonSerializer.Deserialize<List<UserSessionDto>>(await sessionsResp.Content.ReadAsStringAsync(), JsonOpts)!;
                Assert.Equal(2, sessions.Count);
                Assert.Contains(sessions, s => s.DeviceInfo == "Chrome-Windows" && s.IsCurrentSession);
                var sessionAId = sessions.First(s => s.DeviceInfo == "Android-Pixel9").Id;

                // Other user cannot revoke Admin's session
                var idorResp = await client.SendAsync(AuthedJson(HttpMethod.Delete, $"/api/Auth/sessions/{sessionAId}", otherLogin.Token));
                Assert.Equal(HttpStatusCode.NotFound, idorResp.StatusCode);

                // Admin revokes ONLY Device A
                var revokeAResp = await client.SendAsync(AuthedJson(HttpMethod.Delete, $"/api/Auth/sessions/{sessionAId}", deviceB.Token));
                Assert.Equal(HttpStatusCode.OK, revokeAResp.StatusCode);

                // Device A refresh token fails (401) while Device B refresh token still succeeds (200)
                var refreshAResp = await client.PostAsJsonAsync("/api/Auth/refresh", new { refreshToken = deviceA.RefreshToken });
                Assert.Equal(HttpStatusCode.Unauthorized, refreshAResp.StatusCode);

                var refreshBResp = await client.PostAsJsonAsync("/api/Auth/refresh", new { refreshToken = deviceB.RefreshToken });
                Assert.Equal(HttpStatusCode.OK, refreshBResp.StatusCode);
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        [Fact]
        public async Task IdempotencyKey_PreventsDuplicateOrdersPaymentsVouchers_BlocksMismatchAndInFlight()
        {
            var dbName = $"KhoDb_Test_IDM_{Guid.NewGuid():N}"[..24];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoIdm_{Guid.NewGuid():N}");
            string? connStr = null;

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, tempRoot, out connStr);
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

                var login = await LoginAsync(client, "rt-admin@kho.test", "RtAdmin@2026!");

                int customerId;
                int productId;
                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var cat = new Category { Name = "IdempCat", Description = "Test" };
                    var cust = new Customer { Name = "Khách Idemp", Phone = "0905556667", Address = "HN" };
                    db.Categories.Add(cat);
                    db.Customers.Add(cust);
                    await db.SaveChangesAsync();

                    var prod = new Product
                    {
                        Sku = "IDEMP-01",
                        Name = "SP Idempotency",
                        CategoryId = cat.Id,
                        Price = 100000m,
                        CostPrice = 60000m,
                        StockQuantity = 20,
                        MinStockLevel = 2
                    };
                    db.Products.Add(prod);
                    await db.SaveChangesAsync();
                    customerId = cust.Id;
                    productId = prod.Id;
                }

                // 1. POST /api/Orders twice with same Idempotency-Key -> stock reduced ONCE
                var orderKey = $"ord-key-{Guid.NewGuid():N}";
                var orderPayload = new
                {
                    customerId,
                    status = "PENDING",
                    paidAmount = 0,
                    orderItems = new[] { new { productId, quantity = 4, price = 100000 } }
                };

                var o1Resp = await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/Orders", login.Token, orderPayload, orderKey));
                Assert.Equal(HttpStatusCode.Created, o1Resp.StatusCode);
                var o1 = JsonSerializer.Deserialize<OrderDto>(await o1Resp.Content.ReadAsStringAsync(), JsonOpts)!;

                var o2Resp = await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/Orders", login.Token, orderPayload, orderKey));
                Assert.Equal(HttpStatusCode.Created, o2Resp.StatusCode);
                Assert.True(o2Resp.Headers.TryGetValues("X-Idempotency-Replayed", out var replayedVals));
                Assert.Contains("true", replayedVals);
                var o2 = JsonSerializer.Deserialize<OrderDto>(await o2Resp.Content.ReadAsStringAsync(), JsonOpts)!;
                Assert.Equal(o1.Id, o2.Id);

                // Reuse same orderKey with different payload -> 422 UnprocessableEntity
                var diffPayload = new
                {
                    customerId,
                    status = "PENDING",
                    paidAmount = 0,
                    orderItems = new[] { new { productId, quantity = 9, price = 100000 } }
                };
                var mismatchResp = await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/Orders", login.Token, diffPayload, orderKey));
                Assert.Equal(HttpStatusCode.UnprocessableEntity, mismatchResp.StatusCode);

                // 2. POST /api/Orders/{id}/payments twice with same key -> PaidAmount added ONCE (150,000)
                var payKey = $"pay-key-{Guid.NewGuid():N}";
                var payPayload = new { amount = 150000, paymentMethod = "Cash", note = "Thu 150k" };
                var p1Resp = await client.SendAsync(AuthedJson(HttpMethod.Post, $"/api/Orders/{o1.Id}/payments", login.Token, payPayload, payKey));
                Assert.Equal(HttpStatusCode.Created, p1Resp.StatusCode);
                var p2Resp = await client.SendAsync(AuthedJson(HttpMethod.Post, $"/api/Orders/{o1.Id}/payments", login.Token, payPayload, payKey));
                Assert.Equal(HttpStatusCode.Created, p2Resp.StatusCode);

                // 3. POST /api/InventoryVouchers twice with same key -> +5 stock added ONCE (20 - 4 + 5 = 21)
                var voucherKey = $"vch-key-{Guid.NewGuid():N}";
                var voucherPayload = new
                {
                    type = "IN",
                    warehouseName = "Kho Test",
                    items = new[] { new { productId, quantity = 5, unitPrice = 60000 } }
                };
                var v1Resp = await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/InventoryVouchers", login.Token, voucherPayload, voucherKey));
                Assert.Equal(HttpStatusCode.Created, v1Resp.StatusCode);
                var v2Resp = await client.SendAsync(AuthedJson(HttpMethod.Post, "/api/InventoryVouchers", login.Token, voucherPayload, voucherKey));
                Assert.Equal(HttpStatusCode.Created, v2Resp.StatusCode);

                // 4. In-flight IdempotencyRecord (IsCompleted == false) -> 409 Conflict
                var inFlightKey = $"inflight-{Guid.NewGuid():N}";
                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    db.IdempotencyRecords.Add(new IdempotencyRecord
                    {
                        IdempotencyKey = inFlightKey,
                        UserId = login.User.Id,
                        RequestMethod = "POST",
                        RequestPath = $"/api/orders/{o1.Id}/payments",
                        RequestPayloadHash = "placeholder",
                        IsCompleted = false,
                        CreatedAtUtc = DateTime.UtcNow,
                        ExpiresAtUtc = DateTime.UtcNow.AddMinutes(10)
                    });
                    await db.SaveChangesAsync();
                }

                var conflictResp = await client.SendAsync(AuthedJson(
                    HttpMethod.Post,
                    $"/api/Orders/{o1.Id}/payments",
                    login.Token,
                    new { amount = 50000, paymentMethod = "Cash" },
                    inFlightKey));
                Assert.Equal(HttpStatusCode.Conflict, conflictResp.StatusCode);

                // Final DB consistency check: 1 order, 1 payment (150k), 1 voucher, stock == 21
                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    Assert.Equal(1, await db.Orders.CountAsync());
                    Assert.Equal(1, await db.OrderPayments.CountAsync());
                    var orderEntity = await db.Orders.AsNoTracking().SingleAsync();
                    Assert.Equal(150000m, orderEntity.PaidAmount);

                    Assert.Equal(1, await db.InventoryVouchers.CountAsync(v => v.Type == "IN"));
                    Assert.Equal(1, await db.InventoryVouchers.CountAsync(v => v.Type == "OUT"));
                    var prodEntity = await db.Products.AsNoTracking().SingleAsync();
                    Assert.Equal(21, prodEntity.StockQuantity);
                }
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        [Fact]
        public async Task MigrationLockHelper_SerializesConcurrentCalls_WithSpGetAppLock()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                int activeCount = 0;
                int overlapDetected = 0;

                Task RunLockedAsync() => MigrationLockHelper.ExecuteWithMigrationLockAsync(
                    db.ConnectionString,
                    logger: null,
                    async () =>
                    {
                        var current = Interlocked.Increment(ref activeCount);
                        if (current > 1)
                        {
                            Interlocked.Exchange(ref overlapDetected, 1);
                        }
                        await Task.Delay(150);
                        Interlocked.Decrement(ref activeCount);
                    });

                await Task.WhenAll(RunLockedAsync(), RunLockedAsync(), RunLockedAsync());
                Assert.Equal(0, overlapDetected);
            }
            finally
            {
                await db.DisposeAsync();
            }
        }
    }
}
