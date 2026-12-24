using System.Data;
using KhoBackend.Data;
using KhoBackend.Services.Interfaces;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations.Social
{
    public sealed class MessengerWebhookWorker : BackgroundService
    {
        private const int MaxConcurrency = 4;
        private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(1500);
        private static readonly TimeSpan StaleLockTimeout = TimeSpan.FromMinutes(2);
        private static readonly TimeSpan MaintenanceInterval = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan CompletedRetention = TimeSpan.FromDays(14);

        private readonly MessengerWebhookSignal _signal;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<MessengerWebhookWorker> _logger;

        private sealed record ClaimedWebhookEvent(
            long Id,
            string SenderPsid,
            string? FacebookMid,
            string MessageText,
            bool IsEcho,
            string? EchoAppId,
            int AttemptCount,
            int MaxAttempts);

        public MessengerWebhookWorker(
            MessengerWebhookSignal signal,
            IServiceScopeFactory scopeFactory,
            ILogger<MessengerWebhookWorker> logger)
        {
            _signal = signal;
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var inFlight = new List<Task>(MaxConcurrency);
            var nextMaintenanceUtc = DateTime.MinValue;

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    inFlight.RemoveAll(t => t.IsCompleted);

                    var utcNow = DateTime.UtcNow;
                    if (utcNow >= nextMaintenanceUtc)
                    {
                        await RunMaintenanceAsync(utcNow, stoppingToken);
                        nextMaintenanceUtc = utcNow.Add(MaintenanceInterval);
                    }

                    int availableSlots = MaxConcurrency - inFlight.Count;
                    int claimedCount = 0;

                    for (int i = 0; i < availableSlots && !stoppingToken.IsCancellationRequested; i++)
                    {
                        var claimed = await TryClaimNextEventAsync(stoppingToken);
                        if (claimed == null)
                        {
                            break;
                        }

                        claimedCount++;
                        inFlight.Add(ProcessClaimedEventAsync(claimed, stoppingToken));
                    }

                    inFlight.RemoveAll(t => t.IsCompleted);

                    if (claimedCount == 0)
                    {
                        if (inFlight.Count >= MaxConcurrency)
                        {
                            await Task.WhenAny(inFlight);
                        }
                        else if (inFlight.Count > 0)
                        {
                            var waitSignal = _signal.WaitAsync(PollInterval, stoppingToken);
                            await Task.WhenAny(inFlight.Append(waitSignal));
                        }
                        else
                        {
                            await _signal.WaitAsync(PollInterval, stoppingToken);
                        }
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "MessengerWebhookWorker encountered a polling loop error.");
                    try
                    {
                        await Task.Delay(PollInterval, stoppingToken);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                }
            }

            if (inFlight.Count > 0)
            {
                try
                {
                    await Task.WhenAll(inFlight);
                }
                catch
                {
                    // Individual tasks log and persist retry state safely.
                }
            }
        }

        private async Task RunMaintenanceAsync(DateTime utcNow, CancellationToken cancellationToken)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var staleCutoff = utcNow.Subtract(StaleLockTimeout);
            var recovered = await db.MessengerWebhookEvents
                .Where(e => e.Status == "Processing" && e.LockedAtUtc != null && e.LockedAtUtc < staleCutoff)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(e => e.Status, e => e.AttemptCount >= e.MaxAttempts ? "Failed" : "Pending")
                    .SetProperty(e => e.LockedAtUtc, (DateTime?)null)
                    .SetProperty(e => e.NextAttemptAtUtc, utcNow)
                    .SetProperty(e => e.LastError, "Phục hồi từ worker dừng đột ngột."),
                    cancellationToken);

            if (recovered > 0)
            {
                _logger.LogWarning("Recovered {Count} stale Processing MessengerWebhookEvents.", recovered);
            }

            var retentionCutoff = utcNow.Subtract(CompletedRetention);
            await db.MessengerWebhookEvents
                .Where(e => e.Status == "Completed" && e.ProcessedAtUtc != null && e.ProcessedAtUtc < retentionCutoff)
                .ExecuteDeleteAsync(cancellationToken);
        }

        private async Task<ClaimedWebhookEvent?> TryClaimNextEventAsync(CancellationToken cancellationToken)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var conn = db.Database.GetDbConnection();
            bool shouldClose = conn.State != ConnectionState.Open;
            if (shouldClose)
            {
                await conn.OpenAsync(cancellationToken);
            }

            try
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
;WITH NextEvent AS (
    SELECT TOP (1) e.*
    FROM [MessengerWebhookEvents] AS e WITH (UPDLOCK, READPAST, ROWLOCK)
    WHERE e.[Status] = N'Pending'
      AND e.[NextAttemptAtUtc] <= @nowUtc
      AND e.[AttemptCount] < e.[MaxAttempts]
      AND NOT EXISTS (
          SELECT 1
          FROM [MessengerWebhookEvents] AS p
          WHERE p.[SenderPsid] = e.[SenderPsid]
            AND p.[Status] = N'Processing'
      )
    ORDER BY e.[NextAttemptAtUtc] ASC, e.[Id] ASC
)
UPDATE NextEvent
SET [Status] = N'Processing',
    [LockedAtUtc] = @nowUtc,
    [AttemptCount] = [AttemptCount] + 1
OUTPUT INSERTED.[Id],
       INSERTED.[SenderPsid],
       INSERTED.[FacebookMid],
       INSERTED.[MessageText],
       INSERTED.[IsEcho],
       INSERTED.[EchoAppId],
       INSERTED.[AttemptCount],
       INSERTED.[MaxAttempts];";

                var nowParam = new SqlParameter("@nowUtc", SqlDbType.DateTime2) { Value = DateTime.UtcNow };
                cmd.Parameters.Add(nowParam);

                using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
                if (!await reader.ReadAsync(cancellationToken))
                {
                    return null;
                }

                return new ClaimedWebhookEvent(
                    Id: reader.GetInt64(0),
                    SenderPsid: reader.GetString(1),
                    FacebookMid: reader.IsDBNull(2) ? null : reader.GetString(2),
                    MessageText: reader.GetString(3),
                    IsEcho: reader.GetBoolean(4),
                    EchoAppId: reader.IsDBNull(5) ? null : reader.GetString(5),
                    AttemptCount: reader.GetInt32(6),
                    MaxAttempts: reader.GetInt32(7));
            }
            finally
            {
                if (shouldClose && conn.State == ConnectionState.Open)
                {
                    await conn.CloseAsync();
                }
            }
        }

        private async Task ProcessClaimedEventAsync(ClaimedWebhookEvent item, CancellationToken stoppingToken)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var salesService = scope.ServiceProvider.GetRequiredService<IMessengerSalesService>();
                await salesService.HandleIncomingMessageAsync(
                    senderPsid: item.SenderPsid,
                    facebookMid: item.FacebookMid,
                    text: item.MessageText,
                    isEcho: item.IsEcho,
                    echoAppId: item.EchoAppId,
                    sendToFacebook: true,
                    senderNameOverride: null,
                    bypassBotEnabledCheck: false,
                    cancellationToken: stoppingToken);

                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var now = DateTime.UtcNow;
                await db.MessengerWebhookEvents
                    .Where(e => e.Id == item.Id)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(e => e.Status, "Completed")
                        .SetProperty(e => e.ProcessedAtUtc, now)
                        .SetProperty(e => e.LockedAtUtc, (DateTime?)null)
                        .SetProperty(e => e.LastError, (string?)null),
                        CancellationToken.None);

                _signal.Notify();
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                await ReleaseEventAfterShutdownAsync(item);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "MessengerWebhookWorker failed processing event {EventId} for PSID {Psid} (attempt {Attempt}/{Max}).",
                    item.Id, item.SenderPsid, item.AttemptCount, item.MaxAttempts);

                await MarkEventFailedOrRetryAsync(item, ex.Message);
            }
        }

        private async Task ReleaseEventAfterShutdownAsync(ClaimedWebhookEvent item)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var now = DateTime.UtcNow;
                await db.MessengerWebhookEvents
                    .Where(e => e.Id == item.Id)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(e => e.Status, "Pending")
                        .SetProperty(e => e.AttemptCount, e => e.AttemptCount > 0 ? e.AttemptCount - 1 : 0)
                        .SetProperty(e => e.LockedAtUtc, (DateTime?)null)
                        .SetProperty(e => e.NextAttemptAtUtc, now),
                        CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not release MessengerWebhookEvent {EventId} during shutdown.", item.Id);
            }
        }

        private async Task MarkEventFailedOrRetryAsync(ClaimedWebhookEvent item, string errorMessage)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var now = DateTime.UtcNow;
                var exhausted = item.AttemptCount >= item.MaxAttempts;
                var delaySeconds = Math.Min(300, 2 * Math.Pow(2, Math.Max(0, item.AttemptCount - 1)));
                var nextAttemptUtc = now.AddSeconds(delaySeconds);
                var safeError = errorMessage.Length <= 512 ? errorMessage : errorMessage[..512];

                await db.MessengerWebhookEvents
                    .Where(e => e.Id == item.Id)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(e => e.Status, exhausted ? "Failed" : "Pending")
                        .SetProperty(e => e.LockedAtUtc, (DateTime?)null)
                        .SetProperty(e => e.NextAttemptAtUtc, nextAttemptUtc)
                        .SetProperty(e => e.LastError, safeError),
                        CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed persisting retry state for MessengerWebhookEvent {EventId}.", item.Id);
            }
        }
    }
}
