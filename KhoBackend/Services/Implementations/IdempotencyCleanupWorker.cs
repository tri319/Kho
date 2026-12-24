using KhoBackend.Data;
using Microsoft.EntityFrameworkCore;

namespace KhoBackend.Services.Implementations
{
    public sealed class IdempotencyCleanupWorker : BackgroundService
    {
        private static readonly TimeSpan Interval = TimeSpan.FromMinutes(30);
        private static readonly TimeSpan InitialDelay = TimeSpan.FromMinutes(2);
        private const int BatchSize = 500;

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<IdempotencyCleanupWorker> _logger;

        public IdempotencyCleanupWorker(
            IServiceScopeFactory scopeFactory,
            ILogger<IdempotencyCleanupWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                await Task.Delay(InitialDelay, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }

            using var timer = new PeriodicTimer(Interval);
            do
            {
                try
                {
                    await CleanupExpiredAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "IdempotencyCleanupWorker encountered an error.");
                }
            }
            while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken));
        }

        private async Task CleanupExpiredAsync(CancellationToken cancellationToken)
        {
            var nowUtc = DateTime.UtcNow;
            var stalePendingCutoff = nowUtc.AddMinutes(-15);
            int totalDeleted = 0;

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            for (int batch = 0; batch < 10; batch++)
            {
                var deleted = await db.IdempotencyRecords
                    .Where(r => r.ExpiresAtUtc <= nowUtc || (!r.IsCompleted && r.CreatedAtUtc <= stalePendingCutoff))
                    .OrderBy(r => r.Id)
                    .Take(BatchSize)
                    .ExecuteDeleteAsync(cancellationToken);

                totalDeleted += deleted;
                if (deleted < BatchSize)
                {
                    break;
                }
            }

            if (totalDeleted > 0)
            {
                _logger.LogInformation("IdempotencyCleanupWorker removed {Count} expired/stale records.", totalDeleted);
            }
        }
    }
}
