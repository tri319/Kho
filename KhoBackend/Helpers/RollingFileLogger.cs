using System.Text;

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
        private readonly object _writeLock = new();
        private DateTime _lastCleanupDateUtc = DateTime.MinValue;
        private bool _disposed;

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
        }

        public ILogger CreateLogger(string categoryName)
            => new RollingFileLogger(this, categoryName);

        internal bool IsEnabled(LogLevel logLevel)
            => !_disposed && logLevel >= _minLevel && logLevel != LogLevel.None;

        internal void WriteLine(LogLevel logLevel, string categoryName, EventId eventId, string message, Exception? exception)
        {
            if (_disposed) return;

            var nowUtc = DateTime.UtcNow;
            var corrId = CorrelationContext.CorrelationId ?? "-";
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
              .Append(" [").Append(categoryName);
            if (eventId.Id != 0)
            {
                sb.Append(':').Append(eventId.Id);
            }
            sb.Append("] ").Append(message);

            if (exception != null)
            {
                sb.AppendLine().Append(exception);
            }

            var line = sb.ToString();
            var filePath = Path.Combine(_directory, $"khoxr-{nowUtc:yyyyMMdd}.log");

            lock (_writeLock)
            {
                if (_disposed) return;
                try
                {
                    if (!Directory.Exists(_directory))
                    {
                        Directory.CreateDirectory(_directory);
                    }

                    using var fs = new FileStream(filePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                    using var sw = new StreamWriter(fs, Encoding.UTF8);
                    sw.WriteLine(line);

                    if (_lastCleanupDateUtc != nowUtc.Date)
                    {
                        CleanupExpiredFiles(nowUtc.Date);
                        _lastCleanupDateUtc = nowUtc.Date;
                    }
                }
                catch
                {
                    // Avoid crashing request pipeline on secondary file-logging errors
                }
            }
        }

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
            lock (_writeLock)
            {
                _disposed = true;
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
