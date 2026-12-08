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
            await ExecuteWithAppLockCoreAsync(
                connectionString,
                DefaultLockResource,
                DefaultLockTimeoutMs,
                throwOnLockTimeout: true,
                logger,
                migrationAction,
                cancellationToken);
        }

        public static Task<bool> TryExecuteWithAppLockAsync(
            string? connectionString,
            string lockResource,
            int lockTimeoutMs,
            ILogger? logger,
            Func<Task> action,
            CancellationToken cancellationToken = default)
        {
            return ExecuteWithAppLockCoreAsync(
                connectionString,
                lockResource,
                lockTimeoutMs,
                throwOnLockTimeout: false,
                logger,
                action,
                cancellationToken);
        }

        private static async Task<bool> ExecuteWithAppLockCoreAsync(
            string? connectionString,
            string lockResource,
            int lockTimeoutMs,
            bool throwOnLockTimeout,
            ILogger? logger,
            Func<Task> action,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                await action();
                return true;
            }

            SqlConnection? lockConn = null;
            var acquired = false;
            try
            {
                lockConn = await OpenLockConnectionAsync(connectionString, cancellationToken);

                await using (var acquireCmd = lockConn.CreateCommand())
                {
                    acquireCmd.CommandType = CommandType.Text;
                    acquireCmd.CommandTimeout = Math.Max(30, (lockTimeoutMs / 1000) + 30);
                    acquireCmd.CommandText = @"
DECLARE @res int;
EXEC @res = sp_getapplock
    @Resource = @resource,
    @LockMode = 'Exclusive',
    @LockOwner = 'Session',
    @LockTimeout = @timeoutMs;
SELECT @res;";
                    acquireCmd.Parameters.Add(new SqlParameter("@resource", SqlDbType.NVarChar, 255) { Value = lockResource });
                    acquireCmd.Parameters.Add(new SqlParameter("@timeoutMs", SqlDbType.Int) { Value = lockTimeoutMs });

                    var rawResult = await acquireCmd.ExecuteScalarAsync(cancellationToken);
                    var lockResult = rawResult is int i ? i : Convert.ToInt32(rawResult);
                    if (lockResult < 0)
                    {
                        if (throwOnLockTimeout)
                        {
                            throw new TimeoutException(
                                $"Không thể chiếm khóa phân tán SQL Server sp_getapplock ({lockResource}), mã trả về: {lockResult}.");
                        }

                        logger?.LogInformation(
                            "Skipped execution because SQL Server distributed app lock {Resource} is held by another instance (result={Result}).",
                            lockResource,
                            lockResult);
                        return false;
                    }

                    acquired = true;
                    logger?.LogInformation(
                        "Acquired SQL Server distributed app lock {Resource} (result={Result}).",
                        lockResource,
                        lockResult);
                }

                await action();
                return true;
            }
            finally
            {
                if (lockConn != null)
                {
                    try
                    {
                        if (acquired && lockConn.State == ConnectionState.Open)
                        {
                            await using var releaseCmd = lockConn.CreateCommand();
                            releaseCmd.CommandType = CommandType.Text;
                            releaseCmd.CommandText = @"
IF APPLOCK_MODE('public', @resource, 'Session') <> 'NoLock'
    EXEC sp_releaseapplock @Resource = @resource, @LockOwner = 'Session';";
                            releaseCmd.Parameters.Add(new SqlParameter("@resource", SqlDbType.NVarChar, 255) { Value = lockResource });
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
