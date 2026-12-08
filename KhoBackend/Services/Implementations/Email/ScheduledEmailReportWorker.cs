using KhoBackend.Services.Interfaces;

namespace KhoBackend.Services.Implementations.Email
{
    public class ScheduledEmailReportWorker : BackgroundService
    {
        private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(15);

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<ScheduledEmailReportWorker> _logger;

        public ScheduledEmailReportWorker(
            IServiceScopeFactory scopeFactory,
            ILogger<ScheduledEmailReportWorker> logger)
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

            using var timer = new PeriodicTimer(CheckInterval);
            do
            {
                try
                {
                    await RunOnceAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error in ScheduledEmailReportWorker tick.");
                }
            }
            while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken));
        }

        public async Task<bool> RunOnceAsync(CancellationToken cancellationToken = default)
        {
            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IAiEmailReportService>();
            return await service.ProcessScheduledReportIfDueAsync(cancellationToken: cancellationToken);
        }
    }
}
