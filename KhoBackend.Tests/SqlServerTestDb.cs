using System.Text.Json;
using KhoBackend.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace KhoBackend.Tests
{
    public sealed class SqlServerTestDb : IAsyncLifetime
    {
        public AppDbContext Context { get; private set; } = null!;
        public string DatabaseName { get; } = $"KhoDb_Test_{Guid.NewGuid():N}"[..22];
        public string ConnectionString { get; private set; } = string.Empty;

        public AppDbContext CreateNewContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer(ConnectionString)
                .Options;
            return new AppDbContext(options);
        }

        public async Task InitializeAsync()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("JWT_SECRET_KEY")))
            {
                Environment.SetEnvironmentVariable("JWT_SECRET_KEY", "TestSecretKeyForUnitTestingWhichIsAtLeast32CharsLong!");
            }
            var baseConnStr = ResolveBaseConnectionString();
            var builder = new SqlConnectionStringBuilder(baseConnStr)
            {
                InitialCatalog = DatabaseName,
                TrustServerCertificate = true,
                MultipleActiveResultSets = true
            };
            ConnectionString = builder.ConnectionString;

            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer(ConnectionString)
                .Options;

            Context = new AppDbContext(options);
            await Context.Database.MigrateAsync();
            await SchemaUpgradeHelper.EnsureAdvancedColumnsAsync(Context);
        }

        public async Task DisposeAsync()
        {
            if (Context != null)
            {
                await Context.Database.EnsureDeletedAsync();
                await Context.DisposeAsync();
            }
        }

        public static IConfiguration CreateTestConfiguration()
        {
            return new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["JWT_SECRET_KEY"] = "TestSecretKeyForUnitTestingWhichIsAtLeast32CharsLong!",
                    ["Jwt:Issuer"] = "KhoTestIssuer",
                    ["Jwt:Audience"] = "KhoTestAudience",
                    ["SeedDemoData"] = "true"
                })
                .Build();
        }

        private static string ResolveBaseConnectionString()
        {
            var env = Environment.GetEnvironmentVariable("KHO_TEST_SQLSERVER");
            if (!string.IsNullOrWhiteSpace(env)) return env;

            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                var devPath = Path.Combine(dir.FullName, "KhoBackend", "appsettings.Development.json");
                var prodPath = Path.Combine(dir.FullName, "KhoBackend", "appsettings.json");

                var conn = TryReadConnStr(devPath) ?? TryReadConnStr(prodPath);
                if (!string.IsNullOrWhiteSpace(conn)) return conn;

                dir = dir.Parent;
            }

            return "Server=KKKK\\SQLEXPRESS;Database=KhoAppDB;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;";
        }

        private static string? TryReadConnStr(string path)
        {
            if (!File.Exists(path)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (doc.RootElement.TryGetProperty("ConnectionStrings", out var cs) &&
                cs.TryGetProperty("DefaultConnection", out var val))
            {
                return val.GetString();
            }
            return null;
        }
    }
}
