using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using KhoBackend.Data;
using KhoBackend.DTOs.Auth;
using KhoBackend.DTOs.Chat;
using KhoBackend.Helpers;
using KhoBackend.Services.Implementations.Copilot;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KhoBackend.Tests
{
    [Collection("EnvDependentTests")]
    public class GoLiveInfrastructureTests
    {
        private static WebApplicationFactory<Program> CreateFactory(
            string dbName,
            string tempRoot,
            out string connStr,
            int aiRequestsPerMinute = 25)
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("JWT_SECRET_KEY")))
            {
                Environment.SetEnvironmentVariable("JWT_SECRET_KEY", "TestSecretKeyForUnitTestingWhichIsAtLeast32CharsLong!");
            }
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_USER", "golive-admin@kho.test");
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_PASSWORD", "GoLiveAdmin@2026!");

            connStr = SqlServerTestDb.BuildTestConnectionString(dbName);
            var capturedConnStr = connStr;

            var keysDir = Path.Combine(tempRoot, "keys");
            var logsDir = Path.Combine(tempRoot, "logs");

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
                        ["Jwt:Audience"] = "KhoAppClients",
                        ["DataProtection:KeysDirectory"] = keysDir,
                        ["Logging:RollingFile:Directory"] = logsDir,
                        ["RateLimiting:AiRequestsPerMinute"] = aiRequestsPerMinute.ToString()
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
                if (Directory.Exists(tempRoot))
                {
                    Directory.Delete(tempRoot, recursive: true);
                }
            }
            catch
            {
                // Best-effort cleanup of temp key/log directories
            }
        }

        [Fact]
        public async Task Health_Ready_CorrelationId_AndStaticCacheHeaders_WorkProperly()
        {
            var dbName = $"KhoDb_GL1_{Guid.NewGuid():N}"[..22];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoGoLiveTest_{Guid.NewGuid():N}");
            string? connStr = null;
            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, tempRoot, out connStr);
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

                // 1. GET /health
                var healthReq = new HttpRequestMessage(HttpMethod.Get, "/health");
                healthReq.Headers.Add("X-Correlation-ID", "gl-trace-001");
                var healthResp = await client.SendAsync(healthReq);
                Assert.Equal(HttpStatusCode.OK, healthResp.StatusCode);
                Assert.True(healthResp.Headers.TryGetValues("X-Correlation-ID", out var corrVals));
                Assert.Contains("gl-trace-001", corrVals);

                var healthJson = await healthResp.Content.ReadFromJsonAsync<JsonElement>();
                Assert.Equal("Healthy", healthJson.GetProperty("status").GetString());

                // 2. GET /health/ready checks real SQL Server connection
                var readyResp = await client.GetAsync("/health/ready");
                Assert.Equal(HttpStatusCode.OK, readyResp.StatusCode);
                var readyJson = await readyResp.Content.ReadFromJsonAsync<JsonElement>();
                Assert.Equal("Ready", readyJson.GetProperty("status").GetString());
                Assert.Equal("Connected", readyJson.GetProperty("database").GetString());

                // 3. Static JS & HTML return no-cache, must-revalidate
                var jsResp = await client.GetAsync("/app.js");
                Assert.Equal(HttpStatusCode.OK, jsResp.StatusCode);
                Assert.True(jsResp.Headers.CacheControl != null);
                Assert.True(jsResp.Headers.CacheControl!.NoCache);
                Assert.True(jsResp.Headers.CacheControl!.MustRevalidate);

                var htmlResp = await client.GetAsync("/index.html");
                Assert.Equal(HttpStatusCode.OK, htmlResp.StatusCode);
                Assert.True(htmlResp.Headers.CacheControl != null);
                Assert.True(htmlResp.Headers.CacheControl!.NoCache);
                Assert.True(htmlResp.Headers.CacheControl!.MustRevalidate);

                // Verify rolling log file was initialized inside temp logsDir
                Assert.True(Directory.Exists(Path.Combine(tempRoot, "logs")));

                // 4. GET /health/ready returns 503 if a migration is pending & SchemaUpgradeHelper never mutates data
                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                    // Temporarily drop constraint, insert negative stock, run SchemaUpgradeHelper -> must preserve -5 without silent UPDATE
                    await db.Database.ExecuteSqlRawAsync(@"
                        IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Products_Stock_NonNegative')
                            ALTER TABLE [Products] DROP CONSTRAINT [CK_Products_Stock_NonNegative];
                        INSERT INTO [Categories] ([Name]) VALUES (N'Cat Patch Check');
                        DECLARE @cid int = SCOPE_IDENTITY();
                        INSERT INTO [Products] ([Sku], [Name], [CategoryId], [Price], [CostPrice], [StockQuantity], [MinStockLevel], [CreatedAt])
                        VALUES (N'NEG-CHK-01', N'SP âm tồn', @cid, 1000, 500, -5, 1, GETUTCDATE());
                    ");

                    await SchemaUpgradeHelper.EnsureAdvancedColumnsAsync(db);
                    var stockAfterPatch = await db.Products.AsNoTracking()
                        .Where(p => p.Sku == "NEG-CHK-01")
                        .Select(p => p.StockQuantity)
                        .FirstAsync();
                    Assert.Equal(-5, stockAfterPatch);

                    // Remove latest migration record from __EFMigrationsHistory -> /health/ready must return 503
                    await db.Database.ExecuteSqlRawAsync(
                        "DELETE FROM [__EFMigrationsHistory] WHERE [MigrationId] LIKE '%AddPaymentLedgerAndOrderHoldExpiry';");
                }

                var unreadyResp = await client.GetAsync("/health/ready");
                Assert.Equal(HttpStatusCode.ServiceUnavailable, unreadyResp.StatusCode);
                var unreadyJson = await unreadyResp.Content.ReadFromJsonAsync<JsonElement>();
                Assert.Equal("Unready", unreadyJson.GetProperty("status").GetString());
                Assert.Equal("PendingMigrations", unreadyJson.GetProperty("database").GetString());
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        [Fact]
        public async Task AiApiConfig_EncryptsApiKeyInSqlServer_DecryptsInService_AndMasksDto()
        {
            var dbName = $"KhoDb_GL2_{Guid.NewGuid():N}"[..22];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoGoLiveTest_{Guid.NewGuid():N}");
            string? connStr = null;
            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, tempRoot, out connStr);
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

                var loginResp = await client.PostAsJsonAsync("/api/Auth/Login", new
                {
                    email = "golive-admin@kho.test",
                    password = "GoLiveAdmin@2026!"
                });
                Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
                var token = (await loginResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

                const string rawSecretKey = "AIzaSyGoLiveSecretKey1234567890";
                var updateResp = await client.PutAsJsonAsync("/api/Chat/Config", new UpdateAiConfigRequestDto
                {
                    ProviderName = "Gemini",
                    ApiKey = rawSecretKey,
                    ModelName = "gemini-3.5-flash",
                    IsEnabled = true
                });
                Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);

                var updateDto = await updateResp.Content.ReadFromJsonAsync<UpdateAiConfigResponseDto>();
                Assert.NotNull(updateDto);
                Assert.True(updateDto!.HasApiKey);
                Assert.Equal("AIzaSy***7890", updateDto.MaskedApiKey);

                // Inspect raw database column directly: must be DP1-encrypted, never plaintext
                using (var scope = factory.Services.CreateScope())
                {
                    var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var provider = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>();
                    var gw = scope.ServiceProvider.GetRequiredService<ILlmGatewayService>();

                    var dbCfg = await ctx.AiApiConfigs.AsNoTracking().FirstAsync();
                    Assert.StartsWith(AiApiKeyProtector.EncryptedPrefix, dbCfg.ApiKey);
                    Assert.NotEqual(rawSecretKey, dbCfg.ApiKey);
                    Assert.DoesNotContain("GoLiveSecretKey", dbCfg.ApiKey);

                    var gwCfg = await gw.GetOrCreateConfigAsync();
                    var decrypted = AiApiKeyProtector.Unprotect(provider, gwCfg.ApiKey);
                    Assert.Equal(rawSecretKey, decrypted);
                }

                // GET /api/Chat/Config masks key and never returns raw ApiKey
                var getCfgResp = await client.GetFromJsonAsync<AiConfigResponseDto>("/api/Chat/Config");
                Assert.NotNull(getCfgResp);
                Assert.True(getCfgResp!.HasApiKey);
                Assert.Null(getCfgResp.ApiKey);
                Assert.Equal("AIzaSy***7890", getCfgResp.MaskedApiKey);

                // Backward-compatibility: legacy plaintext row in SQL Server still unprotects/masks cleanly
                using (var scope = factory.Services.CreateScope())
                {
                    var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var row = await ctx.AiApiConfigs.FirstAsync();
                    row.ApiKey = "AIzaSyLegacyPlain9988";
                    await ctx.SaveChangesAsync();
                }

                var legacyGetResp = await client.GetFromJsonAsync<AiConfigResponseDto>("/api/Chat/Config");
                Assert.NotNull(legacyGetResp);
                Assert.Equal("AIzaSy***9988", legacyGetResp!.MaskedApiKey);
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        [Fact]
        public async Task AiQuotaRateLimit_AndInstantUserRevocation_EnforceSecurityImmediately()
        {
            var dbName = $"KhoDb_GL3_{Guid.NewGuid():N}"[..22];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoGoLiveTest_{Guid.NewGuid():N}");
            string? connStr = null;
            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, tempRoot, out connStr, aiRequestsPerMinute: 3);
                var adminClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

                var loginResp = await adminClient.PostAsJsonAsync("/api/Auth/Login", new
                {
                    email = "golive-admin@kho.test",
                    password = "GoLiveAdmin@2026!"
                });
                Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
                var adminToken = (await loginResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
                adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

                // 1. ai_quota: 3 allowed, 4th returns 429 Too Many Requests
                HttpStatusCode lastAiStatus = HttpStatusCode.OK;
                for (int i = 1; i <= 4; i++)
                {
                    var resp = await adminClient.PostAsJsonAsync("/api/chat/copilot", new ModuleCopilotRequestDto
                    {
                        Module = "dashboard",
                        TaskType = "daily_briefing"
                    });
                    lastAiStatus = resp.StatusCode;
                }
                Assert.Equal(HttpStatusCode.TooManyRequests, lastAiStatus);

                // 2. Instant revocation when Admin disables Employee account
                var createEmp = await adminClient.PostAsJsonAsync("/api/Users", new
                {
                    name = "Nhan Vien GoLive",
                    email = "emp-golive@kho.test",
                    password = "EmpPassword123!",
                    role = "Employee"
                });
                Assert.Equal(HttpStatusCode.OK, createEmp.StatusCode);
                var createdEmpJson = await createEmp.Content.ReadFromJsonAsync<UserActionResponseDto>();
                var empId = createdEmpJson!.User.Id;

                var empClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var empLoginResp = await empClient.PostAsJsonAsync("/api/Auth/Login", new
                {
                    email = "emp-golive@kho.test",
                    password = "EmpPassword123!"
                });
                Assert.Equal(HttpStatusCode.OK, empLoginResp.StatusCode);
                var empToken = (await empLoginResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
                empClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", empToken);

                // Verify token works initially -> 200 OK
                var okBeforeLock = await empClient.GetAsync("/api/Products");
                Assert.Equal(HttpStatusCode.OK, okBeforeLock.StatusCode);

                // Lock employee account -> cache invalidated immediately -> existing JWT rejected (401)
                var lockResp = await adminClient.PutAsJsonAsync($"/api/Users/{empId}/status", new UpdateUserStatusDto
                {
                    IsActive = false
                });
                Assert.Equal(HttpStatusCode.OK, lockResp.StatusCode);

                var rejectedAfterLock = await empClient.GetAsync("/api/Products");
                Assert.Equal(HttpStatusCode.Unauthorized, rejectedAfterLock.StatusCode);

                // Locked employee cannot log in again -> 403 Forbidden
                var reloginResp = await empClient.PostAsJsonAsync("/api/Auth/Login", new
                {
                    email = "emp-golive@kho.test",
                    password = "EmpPassword123!"
                });
                Assert.Equal(HttpStatusCode.Forbidden, reloginResp.StatusCode);
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }
    }
}
