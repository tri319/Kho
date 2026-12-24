using System.Collections.Concurrent;

namespace KhoBackend.Services.Implementations.Copilot
{
    /// <summary>
    /// Theo dõi & đặt chỗ (reserve) mức tiêu thụ Token AI theo ngày UTC một cách nguyên tử
    /// nhằm ngăn vượt ngân sách DailyTokenBudget khi nhiều request tới đồng thời.
    /// </summary>
    public sealed class AiTokenBudgetTracker
    {
        private readonly object _gate = new();
        private readonly ConcurrentDictionary<DateOnly, long> _dailyUsage = new();

        public long GetUsedToday()
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            lock (_gate)
            {
                return _dailyUsage.TryGetValue(today, out var used) ? used : 0L;
            }
        }

        public bool TryReserve(long estimatedTokens, long dailyBudget, out long usedAfterReserve)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            lock (_gate)
            {
                PruneOldEntriesLocked(today);
                var current = _dailyUsage.GetValueOrDefault(today, 0L);
                if (dailyBudget > 0 && current >= dailyBudget)
                {
                    usedAfterReserve = current;
                    return false;
                }

                var reserve = Math.Max(0L, estimatedTokens);
                var next = current + reserve;
                _dailyUsage[today] = next;
                usedAfterReserve = next;
                return true;
            }
        }

        public long Reconcile(long reservedTokens, long actualTokens)
        {
            var delta = actualTokens - Math.Max(0L, reservedTokens);
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            lock (_gate)
            {
                var current = _dailyUsage.GetValueOrDefault(today, 0L);
                var next = Math.Max(0L, current + delta);
                _dailyUsage[today] = next;
                return next;
            }
        }

        public long AddUsage(long tokens)
        {
            if (tokens <= 0) return GetUsedToday();

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            lock (_gate)
            {
                PruneOldEntriesLocked(today);
                var next = _dailyUsage.GetValueOrDefault(today, 0L) + tokens;
                _dailyUsage[today] = next;
                return next;
            }
        }

        private void PruneOldEntriesLocked(DateOnly today)
        {
            if (_dailyUsage.Count <= 4) return;
            foreach (var oldDate in _dailyUsage.Keys.ToList())
            {
                if (oldDate < today.AddDays(-1))
                {
                    _dailyUsage.TryRemove(oldDate, out _);
                }
            }
        }
    }
}
