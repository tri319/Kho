using System.Data;
using Microsoft.Data.SqlClient;

namespace KhoBackend.Helpers
{
    public static class MigrationLockHelper
    {
        public const string DefaultLockResource = "KhoXR_Migration_Lock";
        public const int DefaultLockTimeoutMs = 60000;

        public static async Task ExecuteWithMigrationLockAsync(
            string? connectionString,
            ILogger? logger,
            Func<Task> migrationAction,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                await migrationAction();
                return;
            }

            SqlConnection? lockConn = null;
            try
            {
                lockConn = await OpenLockConnectionAsync(connectionString, cancellationToken);

                await using (var acquireCmd = lockConn.CreateCommand())
                {
                    acquireCmd.CommandType = CommandType.Text;
                    acquireCmd.CommandTimeout = 90;
                    acquireCmd.CommandText = @"
DECLARE @res int;
EXEC @res = sp_getapplock
    @Resource = @resource,
    @LockMode = 'Exclusive',
    @LockOwner = 'Session',
    @LockTimeout = @timeoutMs;
SELECT @res;";
                    acquireCmd.Parameters.Add(new SqlParameter("@resource", SqlDbType.NVarChar, 255) { Value = DefaultLockResource });
                    acquireCmd.Parameters.Add(new SqlParameter("@timeoutMs", SqlDbType.Int) { Value = DefaultLockTimeoutMs });

                    var rawResult = await acquireCmd.ExecuteScalarAsync(cancellationToken);
                    var lockResult = rawResult is int i ? i : Convert.ToInt32(rawResult);
                    if (lockResult < 0)
                    {
                        throw new TimeoutException(
                            $"Không thể chiếm khóa phân tán SQL Server sp_getapplock ({DefaultLockResource}), mã trả về: {lockResult}.");
                    }

                    logger?.LogInformation(
                        "Acquired SQL Server distributed migration lock {Resource} (result={Result}).",
                        DefaultLockResource,
                        lockResult);
                }

                await migrationAction();
            }
            finally
            {
                if (lockConn != null)
                {
                    try
                    {
                        if (lockConn.State == ConnectionState.Open)
                        {
                            await using var releaseCmd = lockConn.CreateCommand();
                            releaseCmd.CommandType = CommandType.Text;
                            releaseCmd.CommandText = @"
IF APPLOCK_MODE('public', @resource, 'Session') <> 'NoLock'
    EXEC sp_releaseapplock @Resource = @resource, @LockOwner = 'Session';";
                            releaseCmd.Parameters.Add(new SqlParameter("@resource", SqlDbType.NVarChar, 255) { Value = DefaultLockResource });
                            await releaseCmd.ExecuteNonQueryAsync(CancellationToken.None);
                        }
                    }
                    catch
                    {
                        // Closing connection automatically releases Session-owned applock
                    }
                    finally
                    {
                        await lockConn.DisposeAsync();
                    }
                }
            }
        }

        private static async Task<SqlConnection> OpenLockConnectionAsync(string connectionString, CancellationToken ct)
        {
            var primaryConn = new SqlConnection(connectionString);
            try
            {
                await primaryConn.OpenAsync(ct);
                return primaryConn;
            }
            catch (SqlException ex) when (ex.Number == 4060)
            {
                // Target database does not exist yet on first initialization; acquire server-level lock on master
                await primaryConn.DisposeAsync();
                var builder = new SqlConnectionStringBuilder(connectionString)
                {
                    InitialCatalog = "master"
                };
                var masterConn = new SqlConnection(builder.ConnectionString);
                await masterConn.OpenAsync(ct);
                return masterConn;
            }
            catch
            {
                await primaryConn.DisposeAsync();
                throw;
            }
        }
    }
}
