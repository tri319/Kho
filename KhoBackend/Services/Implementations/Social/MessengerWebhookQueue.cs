using System.Threading.Channels;
using KhoBackend.Data;
using KhoBackend.Models;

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
        Task EnqueueBatchAsync(IReadOnlyList<MessengerWebhookWorkItem> items, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// In-process wake-up doorbell only; durable event payloads live in SQL Server MessengerWebhookEvents.
    /// </summary>
    public sealed class MessengerWebhookSignal
    {
        private readonly Channel<bool> _doorbell = Channel.CreateBounded<bool>(new BoundedChannelOptions(1)
        {
            SingleReader = true,
            SingleWriter = false,
            FullMode = BoundedChannelFullMode.DropWrite
        });

        public void Notify() => _doorbell.Writer.TryWrite(true);

        public async Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeout);
            try
            {
                await _doorbell.Reader.ReadAsync(timeoutCts.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // Timeout elapsed — worker polls SQL outbox normally.
            }
        }
    }

    public sealed class SqlMessengerWebhookQueue : IMessengerWebhookQueue
    {
        private readonly AppDbContext _context;
        private readonly MessengerWebhookSignal _signal;

        public SqlMessengerWebhookQueue(AppDbContext context, MessengerWebhookSignal signal)
        {
            _context = context;
            _signal = signal;
        }

        public async ValueTask EnqueueAsync(MessengerWebhookWorkItem item, CancellationToken cancellationToken = default)
        {
            await EnqueueBatchAsync(new[] { item }, cancellationToken);
        }

        public async Task EnqueueBatchAsync(IReadOnlyList<MessengerWebhookWorkItem> items, CancellationToken cancellationToken = default)
        {
            if (items == null || items.Count == 0)
            {
                return;
            }

            var utcNow = DateTime.UtcNow;
            var entities = items.Select(item => new MessengerWebhookEvent
            {
                SenderPsid = Truncate(item.SenderPsid, 64),
                FacebookMid = string.IsNullOrWhiteSpace(item.FacebookMid) ? null : Truncate(item.FacebookMid, 128),
                MessageText = item.MessageText ?? string.Empty,
                IsEcho = item.IsEcho,
                EchoAppId = string.IsNullOrWhiteSpace(item.EchoAppId) ? null : Truncate(item.EchoAppId, 64),
                Status = "Pending",
                AttemptCount = 0,
                MaxAttempts = 5,
                NextAttemptAtUtc = utcNow,
                CreatedAtUtc = utcNow
            }).ToList();

            _context.MessengerWebhookEvents.AddRange(entities);
            await _context.SaveChangesAsync(cancellationToken);
            _signal.Notify();
        }

        private static string Truncate(string? value, int maxLength)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }
            return value.Length <= maxLength ? value : value[..maxLength];
        }
    }
}
