using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Globalization;
using System.Text;

namespace KhoBackend.Helpers
{
    /// <summary>
    /// Quan sát hệ thống chuẩn OpenTelemetry (.NET Meter + ActivitySource) và bộ xuất chuẩn Prometheus Text Exposition.
    /// </summary>
    public static class KhoTelemetry
    {
        public const string MeterName = "KhoXR.Enterprise";
        public const string ActivitySourceName = "KhoXR.Tracing";

        public static readonly Meter EnterpriseMeter = new(MeterName, "1.0.0");
        public static readonly ActivitySource TracingSource = new(ActivitySourceName, "1.0.0");

        private static readonly Counter<long> OrdersCreatedCounter =
            EnterpriseMeter.CreateCounter<long>("khoxr_orders_created_total", description: "Tong so don hang da tao thanh cong");
        private static readonly Counter<long> OrdersReturnedCounter =
            EnterpriseMeter.CreateCounter<long>("khoxr_orders_returned_total", description: "Tong so phieu hoan tra hang da xu ly");
        private static readonly Counter<long> StockLockConflictsCounter =
            EnterpriseMeter.CreateCounter<long>("khoxr_stock_lock_conflicts_total", description: "So lan xung dot khoa ton kho hoac tranh chap dong thoi");
        private static readonly Counter<long> AuthFailuresCounter =
            EnterpriseMeter.CreateCounter<long>("khoxr_auth_failures_total", description: "So lan xac thuc that bai");
        private static readonly Counter<long> TokenReuseAlertsCounter =
            EnterpriseMeter.CreateCounter<long>("khoxr_token_reuse_alerts_total", description: "So canh bao tai su dung Refresh Token");
        private static readonly Counter<long> IdempotencyHitsCounter =
            EnterpriseMeter.CreateCounter<long>("khoxr_idempotency_hits_total", description: "So lan chan/phat lai yeu cau trung lap Idempotency-Key");
        private static readonly Histogram<double> HttpDurationHistogram =
            EnterpriseMeter.CreateHistogram<double>("khoxr_http_request_duration_ms", unit: "ms", description: "Do tre xu ly HTTP request");
        private static readonly Histogram<double> AiGatewayDurationHistogram =
            EnterpriseMeter.CreateHistogram<double>("khoxr_ai_gateway_duration_ms", unit: "ms", description: "Do tre goi cong AI Gateway");

        private static long _ordersCreated;
        private static long _ordersReturned;
        private static long _stockLockConflicts;
        private static long _authFailures;
        private static long _tokenReuseAlerts;
        private static long _idempotencyHits;

        private static readonly double[] DurationBoundsMs = { 5, 10, 25, 50, 100, 250, 500, 1000, 2500 };
        private static readonly LockFreeHistogram _httpHistogram = new(DurationBoundsMs);
        private static readonly LockFreeHistogram _aiHistogram = new(DurationBoundsMs);

        public static void RecordOrderCreated()
        {
            OrdersCreatedCounter.Add(1);
            Interlocked.Increment(ref _ordersCreated);
        }

        public static void RecordOrderReturned()
        {
            OrdersReturnedCounter.Add(1);
            Interlocked.Increment(ref _ordersReturned);
        }

        public static void RecordStockLockConflict()
        {
            StockLockConflictsCounter.Add(1);
            Interlocked.Increment(ref _stockLockConflicts);
        }

        public static void RecordAuthFailure()
        {
            AuthFailuresCounter.Add(1);
            Interlocked.Increment(ref _authFailures);
        }

        public static void RecordTokenReuseAlert()
        {
            TokenReuseAlertsCounter.Add(1);
            Interlocked.Increment(ref _tokenReuseAlerts);
        }

        public static void RecordIdempotencyHit()
        {
            IdempotencyHitsCounter.Add(1);
            Interlocked.Increment(ref _idempotencyHits);
        }

        public static void RecordHttpDurationMs(double durationMs, string? method = null, int? statusCode = null)
        {
            var clamped = Math.Max(0, durationMs);
            if (!string.IsNullOrEmpty(method) && statusCode.HasValue)
            {
                HttpDurationHistogram.Record(
                    clamped,
                    new KeyValuePair<string, object?>("http.method", method),
                    new KeyValuePair<string, object?>("http.status_code", statusCode.Value));
            }
            else
            {
                HttpDurationHistogram.Record(clamped);
            }

            _httpHistogram.Observe(clamped);
        }

        public static void RecordAiGatewayDurationMs(double durationMs, string? provider = null)
        {
            var clamped = Math.Max(0, durationMs);
            if (!string.IsNullOrEmpty(provider))
            {
                AiGatewayDurationHistogram.Record(
                    clamped,
                    new KeyValuePair<string, object?>("ai.provider", provider));
            }
            else
            {
                AiGatewayDurationHistogram.Record(clamped);
            }

            _aiHistogram.Observe(clamped);
        }

        public static string RenderPrometheusMetrics()
        {
            var sb = new StringBuilder(1536);

            AppendCounter(sb, "khoxr_orders_created_total", "Total orders created", Interlocked.Read(ref _ordersCreated));
            AppendCounter(sb, "khoxr_orders_returned_total", "Total partial order returns processed", Interlocked.Read(ref _ordersReturned));
            AppendCounter(sb, "khoxr_stock_lock_conflicts_total", "Total stock lock or concurrency conflicts", Interlocked.Read(ref _stockLockConflicts));
            AppendCounter(sb, "khoxr_auth_failures_total", "Total authentication failures", Interlocked.Read(ref _authFailures));
            AppendCounter(sb, "khoxr_token_reuse_alerts_total", "Total refresh token reuse theft alerts", Interlocked.Read(ref _tokenReuseAlerts));
            AppendCounter(sb, "khoxr_idempotency_hits_total", "Total idempotent request replays and duplicate blocks", Interlocked.Read(ref _idempotencyHits));

            _httpHistogram.WritePrometheus(sb, "khoxr_http_request_duration_ms", "HTTP request processing latency in milliseconds");
            _aiHistogram.WritePrometheus(sb, "khoxr_ai_gateway_duration_ms", "External AI gateway call latency in milliseconds");

            return sb.ToString();
        }

        private static void AppendCounter(StringBuilder sb, string name, string help, long value)
        {
            sb.Append("# HELP ").Append(name).Append(' ').AppendLine(help);
            sb.Append("# TYPE ").Append(name).AppendLine(" counter");
            sb.Append(name).Append(' ').AppendLine(value.ToString(CultureInfo.InvariantCulture));
        }

        private sealed class LockFreeHistogram
        {
            private readonly double[] _bounds;
            private readonly long[] _bucketCounts;
            private long _totalCount;
            private long _sumMicros;

            public LockFreeHistogram(double[] bounds)
            {
                _bounds = bounds;
                _bucketCounts = new long[bounds.Length + 1];
            }

            public void Observe(double valueMs)
            {
                Interlocked.Increment(ref _totalCount);
                Interlocked.Add(ref _sumMicros, (long)Math.Round(valueMs * 1000.0));

                bool matched = false;
                for (int i = 0; i < _bounds.Length; i++)
                {
                    if (valueMs <= _bounds[i])
                    {
                        Interlocked.Increment(ref _bucketCounts[i]);
                        matched = true;
                        break;
                    }
                }
                if (!matched)
                {
                    Interlocked.Increment(ref _bucketCounts[^1]);
                }
            }

            public void WritePrometheus(StringBuilder sb, string name, string help)
            {
                sb.Append("# HELP ").Append(name).Append(' ').AppendLine(help);
                sb.Append("# TYPE ").Append(name).AppendLine(" histogram");

                long cumulative = 0;
                for (int i = 0; i < _bounds.Length; i++)
                {
                    cumulative += Interlocked.Read(ref _bucketCounts[i]);
                    sb.Append(name).Append("_bucket{le=\"")
                        .Append(_bounds[i].ToString(CultureInfo.InvariantCulture))
                        .Append("\"} ")
                        .AppendLine(cumulative.ToString(CultureInfo.InvariantCulture));
                }

                cumulative += Interlocked.Read(ref _bucketCounts[^1]);
                sb.Append(name).Append("_bucket{le=\"+Inf\"} ")
                    .AppendLine(cumulative.ToString(CultureInfo.InvariantCulture));

                var sumMs = Interlocked.Read(ref _sumMicros) / 1000.0;
                sb.Append(name).Append("_sum ")
                    .AppendLine(sumMs.ToString("0.###", CultureInfo.InvariantCulture));
                sb.Append(name).Append("_count ")
                    .AppendLine(Interlocked.Read(ref _totalCount).ToString(CultureInfo.InvariantCulture));
            }
        }
    }
}
