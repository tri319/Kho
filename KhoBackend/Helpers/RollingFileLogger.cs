using System.Text;
using System.Threading.Channels;

namespace KhoBackend.Helpers
{
    public static class CorrelationContext
    {
        private static readonly AsyncLocal<string?> Current = new();

        public static string? CorrelationId
        {
            get => Current.Value;
            set => Current.Value = value;
        }
    }

    public sealed class RollingFileLoggerProvider : ILoggerProvider
    {
        private readonly string _directory;
        private readonly int _retentionDays;
        private readonly LogLevel _minLevel;
        private readonly Channel<(DateTime TimestampUtc, string Line)> _queue;
        private readonly Task _writerTask;
        private DateTime _lastCleanupDateUtc = DateTime.MinValue;
        private volatile bool _disposed;

        public RollingFileLoggerProvider(
            string directory,
            int retentionDays = 14,
            LogLevel minLevel = LogLevel.Information)
        {
            _directory = string.IsNullOrWhiteSpace(directory)
                ? Path.Combine(AppContext.BaseDirectory, "logs")
                : directory;
            _retentionDays = Math.Clamp(retentionDays, 1, 90);
            _minLevel = minLevel;

            Directory.CreateDirectory(_directory);
            CleanupExpiredFiles(DateTime.UtcNow.Date);

            _queue = Channel.CreateBounded<(DateTime, string)>(new BoundedChannelOptions(4096)
            {
                SingleReader = true,
                SingleWriter = false,
                FullMode = BoundedChannelFullMode.DropOldest
            });
            _writerTask = Task.Run(DrainQueueAsync);
        }

        public ILogger CreateLogger(string categoryName)
            => new RollingFileLogger(this, categoryName);

        internal bool IsEnabled(LogLevel logLevel)
            => !_disposed && logLevel >= _minLevel && logLevel != LogLevel.None;

        internal void WriteLine(LogLevel logLevel, string categoryName, EventId eventId, string message, Exception? exception)
        {
            if (_disposed) return;

            var nowUtc = DateTime.UtcNow;
            var corrId = SanitizeSingleLine(CorrelationContext.CorrelationId ?? "-");
            var safeCategory = SanitizeSingleLine(categoryName);
            var safeMessage = SanitizeSingleLine(message);
            var levelTag = logLevel switch
            {
                LogLevel.Trace => "TRC",
                LogLevel.Debug => "DBG",
                LogLevel.Information => "INF",
                LogLevel.Warning => "WRN",
                LogLevel.Error => "ERR",
                LogLevel.Critical => "CRT",
                _ => "LOG"
            };

            var sb = new StringBuilder();
            sb.Append(nowUtc.ToString("yyyy-MM-dd HH:mm:ss.fff 'UTC'"))
              .Append(" [").Append(levelTag).Append(']')
              .Append(" [Corr:").Append(corrId).Append(']')
              .Append(" [").Append(safeCategory);
            if (eventId.Id != 0)
            {
                sb.Append(':').Append(eventId.Id);
            }
            sb.Append("] ").Append(safeMessage);

            if (exception != null)
            {
                sb.Append(" | EX: ").Append(SanitizeSingleLine(exception.ToString()));
            }

            _queue.Writer.TryWrite((nowUtc, sb.ToString()));
        }

        private async Task DrainQueueAsync()
        {
            string? currentPath = null;
            StreamWriter? currentWriter = null;
            try
            {
                while (await _queue.Reader.WaitToReadAsync())
                {
                    while (_queue.Reader.TryRead(out var entry))
                    {
                        try
                        {
                            if (!Directory.Exists(_directory))
                            {
                                Directory.CreateDirectory(_directory);
                            }

                            var targetPath = Path.Combine(_directory, $"khoxr-{entry.TimestampUtc:yyyyMMdd}.log");
                            if (!string.Equals(currentPath, targetPath, StringComparison.OrdinalIgnoreCase))
                            {
                                if (currentWriter != null)
                                {
                                    await currentWriter.DisposeAsync();
                                }
                                var fs = new FileStream(targetPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                                currentWriter = new StreamWriter(fs, Encoding.UTF8) { AutoFlush = false };
                                currentPath = targetPath;
                            }

                            await currentWriter!.WriteLineAsync(entry.Line);

                            if (_lastCleanupDateUtc != entry.TimestampUtc.Date)
                            {
                                CleanupExpiredFiles(entry.TimestampUtc.Date);
                                _lastCleanupDateUtc = entry.TimestampUtc.Date;
                            }
                        }
                        catch
                        {
                            // Avoid crashing background writer on secondary file-logging errors
                        }
                    }

                    if (currentWriter != null)
                    {
                        try
                        {
                            await currentWriter.FlushAsync();
                        }
                        catch
                        {
                            // Ignore transient flush contention
                        }
                    }
                }
            }
            finally
            {
                if (currentWriter != null)
                {
                    try
                    {
                        await currentWriter.FlushAsync();
                        await currentWriter.DisposeAsync();
                    }
                    catch
                    {
                        // Ignore dispose error
                    }
                }
            }
        }

        private static string SanitizeSingleLine(string value)
            => string.IsNullOrEmpty(value)
                ? string.Empty
                : value.Replace('\r', ' ').Replace('\n', ' ');

        private void CleanupExpiredFiles(DateTime todayUtc)
        {
            try
            {
                var cutoff = todayUtc.AddDays(-_retentionDays);
                foreach (var file in Directory.GetFiles(_directory, "khoxr-*.log"))
                {
                    var info = new FileInfo(file);
                    if (info.LastWriteTimeUtc < cutoff)
                    {
                        info.Delete();
                    }
                }
            }
            catch
            {
                // Ignore cleanup contention
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _queue.Writer.TryComplete();
            try
            {
                _writerTask.Wait(TimeSpan.FromSeconds(2));
            }
            catch
            {
                // Best-effort drain on shutdown
            }
        }

        private sealed class RollingFileLogger : ILogger
        {
            private readonly RollingFileLoggerProvider _provider;
            private readonly string _categoryName;

            public RollingFileLogger(RollingFileLoggerProvider provider, string categoryName)
            {
                _provider = provider;
                _categoryName = categoryName;
            }

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull
                => null;

            public bool IsEnabled(LogLevel logLevel)
                => _provider.IsEnabled(logLevel);

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                if (!IsEnabled(logLevel)) return;
                var msg = formatter(state, exception);
                if (string.IsNullOrEmpty(msg) && exception == null) return;
                _provider.WriteLine(logLevel, _categoryName, eventId, msg, exception);
            }
        }
    }
}
