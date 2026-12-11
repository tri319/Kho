using System.Threading.Channels;

namespace KhoBackend.Services.Implementations.Social
{
    public sealed record MessengerWebhookWorkItem(
        string SenderPsid,
        string? FacebookMid,
        string MessageText,
        bool IsEcho,
        string? EchoAppId);

    public interface IMessengerWebhookQueue
    {
        ValueTask EnqueueAsync(MessengerWebhookWorkItem item, CancellationToken cancellationToken = default);
        IAsyncEnumerable<MessengerWebhookWorkItem> DequeueAllAsync(CancellationToken cancellationToken);
    }

    public sealed class ChannelMessengerWebhookQueue : IMessengerWebhookQueue
    {
        private readonly Channel<MessengerWebhookWorkItem> _channel;

        public ChannelMessengerWebhookQueue()
        {
            var options = new BoundedChannelOptions(2000)
            {
                SingleReader = true,
                SingleWriter = false,
                FullMode = BoundedChannelFullMode.Wait
            };
            _channel = Channel.CreateBounded<MessengerWebhookWorkItem>(options);
        }

        public ValueTask EnqueueAsync(MessengerWebhookWorkItem item, CancellationToken cancellationToken = default)
        {
            return _channel.Writer.WriteAsync(item, cancellationToken);
        }

        public IAsyncEnumerable<MessengerWebhookWorkItem> DequeueAllAsync(CancellationToken cancellationToken)
        {
            return _channel.Reader.ReadAllAsync(cancellationToken);
        }
    }
}
