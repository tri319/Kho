using System.Text.Json;
using KhoBackend.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace KhoBackend.Tests
{
    public sealed class SqlServerTestDb : IAsyncLifetime, IAsyncDisposable, IDisposable
    {
        private static readonly object SweepLock = new();
        private static Task? _oneTimeSweepTask;
        private int _disposed;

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
            await EnsureOrphanedTestDatabasesSweptOnceAsync(baseConnStr).ConfigureAwait(false);

            ConnectionString = BuildTestConnectionString(DatabaseName, baseConnStr);

            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer(ConnectionString)
                .Options;

            Context = new AppDbContext(options);
            await Context.Database.MigrateAsync().ConfigureAwait(false);
            await SchemaUpgradeHelper.EnsureAdvancedColumnsAsync(Context).ConfigureAwait(false);
        }

        public async Task DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            if (Context != null)
            {
                try
                {
                    await Context.Database.CloseConnectionAsync().ConfigureAwait(false);
                }
                catch
                {
                    // Ignore connection close errors during teardown
                }

                try
                {
                    await Context.DisposeAsync().ConfigureAwait(false);
                }
                catch
                {
                    // Ignore context dispose errors during teardown
                }

                Context = null!;
            }

            SqlConnection.ClearAllPools();

            if (!string.IsNullOrWhiteSpace(ConnectionString))
            {
                await DropDatabaseForceAsync(ConnectionString, DatabaseName).ConfigureAwait(false);
            }
        }

        async ValueTask IAsyncDisposable.DisposeAsync()
        {
            await DisposeAsync().ConfigureAwait(false);
        }

        public void Dispose()
        {
            DisposeAsync().GetAwaiter().GetResult();
        }

        /// <summary>
        /// Chạy đúng 1 lần duy nhất mỗi phiên test: quét và xóa các database tạm (KhoDb_Test_%, KhoDb_GL%, ...)
        /// mồ côi đã tạo quá 15 phút trên master phòng trường hợp lần chạy trước bị tắt ngang.
        /// </summary>
        public static Task EnsureOrphanedTestDatabasesSweptOnceAsync(string? baseConnectionString = null)
        {
            lock (SweepLock)
            {
                _oneTimeSweepTask ??= SweepOrphanedTestDatabasesCoreAsync(
                    baseConnectionString ?? ResolveBaseConnectionString());
                return _oneTimeSweepTask;
            }
        }

        private static async Task SweepOrphanedTestDatabasesCoreAsync(string baseConnectionString)
        {
            try
            {
                var masterConnStr = BuildMasterConnectionString(baseConnectionString);
                await using var conn = new SqlConnection(masterConnStr);
                await conn.OpenAsync().ConfigureAwait(false);

                const string querySql = @"
SELECT [name]
FROM sys.databases
WHERE database_id > 4
  AND [name] <> N'KhoAppDB'
  AND (
      [name] LIKE N'KhoDb_Test_%'
      OR [name] LIKE N'KhoDb_GL%'
      OR [name] LIKE N'KhoDb_Cop_%'
      OR [name] LIKE N'KhoDb_Dash_%'
      OR [name] LIKE N'KhoDb_Adv_%'
      OR [name] LIKE N'KhoDb_Sec_%'
      OR [name] LIKE N'KhoDb_PagedHttp_%'
  )
  AND create_date < DATEADD(MINUTE, -15, GETDATE());";

                var orphanNames = new List<string>();
                await using (var cmd = new SqlCommand(querySql, conn))
                await using (var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false))
                {
                    while (await reader.ReadAsync().ConfigureAwait(false))
                    {
                        orphanNames.Add(reader.GetString(0));
                    }
                }

                foreach (var orphanName in orphanNames)
                {
                    try
                    {
                        await ExecuteDropDatabaseSqlAsync(conn, orphanName).ConfigureAwait(false);
                    }
                    catch
                    {
                        // Best-effort cleanup of stale orphan DB
                    }
                }
            }
            catch
            {
                // Do not fail test startup if sweep hits transient permissions/timing issue
            }
        }

        /// <summary>
        /// Xóa cưỡng bức database test thông qua kết nối trực tiếp tới master:
        /// ClearAllPools() -> ALTER DATABASE SET SINGLE_USER WITH ROLLBACK IMMEDIATE -> DROP DATABASE.
        /// </summary>
        public static async Task DropDatabaseForceAsync(string targetConnectionString, string? databaseName = null)
        {
            if (string.IsNullOrWhiteSpace(targetConnectionString))
            {
                return;
            }

            var targetBuilder = new SqlConnectionStringBuilder(targetConnectionString);
            var dbName = string.IsNullOrWhiteSpace(databaseName)
                ? targetBuilder.InitialCatalog
                : databaseName;

            if (!IsSafeTestDatabaseName(dbName))
            {
                return;
            }

            var masterConnStr = BuildMasterConnectionString(targetBuilder.ConnectionString);

            for (int attempt = 1; attempt <= 3; attempt++)
            {
                SqlConnection.ClearAllPools();
                try
                {
                    await using var masterConn = new SqlConnection(masterConnStr);
                    await masterConn.OpenAsync().ConfigureAwait(false);
                    await ExecuteDropDatabaseSqlAsync(masterConn, dbName).ConfigureAwait(false);
                    return;
                }
                catch
                {
                    if (attempt == 3)
                    {
                        return;
                    }
                    await Task.Delay(120 * attempt).ConfigureAwait(false);
                }
            }
        }

        private static async Task ExecuteDropDatabaseSqlAsync(SqlConnection masterConnection, string dbName)
        {
            if (!IsSafeTestDatabaseName(dbName))
            {
                return;
            }

            var escapedBracketName = $"[{dbName.Replace("]", "]]")}]";
            var sql = $@"
IF DB_ID(@dbName) IS NOT NULL
BEGIN
    ALTER DATABASE {escapedBracketName} SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE {escapedBracketName};
END;";

            await using var cmd = new SqlCommand(sql, masterConnection)
            {
                CommandTimeout = 60
            };
            cmd.Parameters.AddWithValue("@dbName", dbName);
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        private static bool IsSafeTestDatabaseName(string? dbName)
        {
            if (string.IsNullOrWhiteSpace(dbName)) return false;
            if (dbName.Equals("master", StringComparison.OrdinalIgnoreCase) ||
                dbName.Equals("model", StringComparison.OrdinalIgnoreCase) ||
                dbName.Equals("msdb", StringComparison.OrdinalIgnoreCase) ||
                dbName.Equals("tempdb", StringComparison.OrdinalIgnoreCase) ||
                dbName.Equals("KhoAppDB", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return dbName.StartsWith("KhoDb_", StringComparison.OrdinalIgnoreCase);
        }

        public static string BuildTestConnectionString(string databaseName, string? baseConnectionString = null)
        {
            var baseConnStr = baseConnectionString ?? ResolveBaseConnectionString();
            var builder = new SqlConnectionStringBuilder(baseConnStr)
            {
                InitialCatalog = databaseName,
                TrustServerCertificate = true,
                MultipleActiveResultSets = true
            };
            return builder.ConnectionString;
        }

        private static string BuildMasterConnectionString(string sourceConnectionString)
        {
            var builder = new SqlConnectionStringBuilder(sourceConnectionString)
            {
                InitialCatalog = "master",
                TrustServerCertificate = true,
                Pooling = false
            };
            return builder.ConnectionString;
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

        public static string ResolveBaseConnectionString()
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
