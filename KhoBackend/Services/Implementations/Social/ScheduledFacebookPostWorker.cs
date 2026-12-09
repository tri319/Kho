using KhoBackend.Services.Interfaces;

namespace KhoBackend.Services.Implementations.Social
{
    public class ScheduledFacebookPostWorker : BackgroundService
    {
        private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(20);

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<ScheduledFacebookPostWorker> _logger;

        public ScheduledFacebookPostWorker(
            IServiceScopeFactory scopeFactory,
            ILogger<ScheduledFacebookPostWorker> logger)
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
                    _logger.LogError(ex, "Error in ScheduledFacebookPostWorker tick.");
                }
            }
            while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken));
        }

        public async Task<bool> RunOnceAsync(CancellationToken cancellationToken = default)
        {
            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IAiFacebookPostService>();
            return await service.RunScheduledAutoPostAsync(cancellationToken: cancellationToken);
        }
    }
}
