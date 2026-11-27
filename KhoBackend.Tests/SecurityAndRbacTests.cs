using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using KhoBackend.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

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
        public async Task SecurityControls_Rbac_PublicRegisterLocked_HttpOnlyCookie_AndLoginRateLimit()
        {
            var dbName = $"KhoDb_Sec_{Guid.NewGuid():N}"[..22];
            using var factory = CreateFactory(dbName, out var connStr);
            try
            {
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
                await CleanupDbAsync(connStr);
            }
        }
    }
}
