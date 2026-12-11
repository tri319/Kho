using KhoBackend.Services.Interfaces;

namespace KhoBackend.Services.Implementations.Social
{
    public sealed class MessengerWebhookWorker : BackgroundService
    {
        private readonly IMessengerWebhookQueue _queue;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<MessengerWebhookWorker> _logger;

        public MessengerWebhookWorker(
            IMessengerWebhookQueue queue,
            IServiceScopeFactory scopeFactory,
            ILogger<MessengerWebhookWorker> logger)
        {
            _queue = queue;
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await foreach (var item in _queue.DequeueAllAsync(stoppingToken))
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
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "MessengerWebhookWorker failed processing PSID {Psid}.", item.SenderPsid);
                }
            }
        }
    }
}
