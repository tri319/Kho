using System.Collections.Concurrent;

namespace KhoBackend.Services.Implementations.Copilot
{
    /// <summary>
    /// Theo dõi mức tiêu thụ Token AI theo ngày UTC trong phạm vi một instance ứng dụng
    /// để ngăn vượt ngân sách DailyTokenBudget mà không ảnh hưởng chéo giữa các test host.
    /// </summary>
    public sealed class AiTokenBudgetTracker
    {
        private readonly ConcurrentDictionary<DateOnly, long> _dailyUsage = new();

        public long GetUsedToday()
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            return _dailyUsage.TryGetValue(today, out var used) ? Interlocked.Read(ref used) : 0L;
        }

        public long AddUsage(long tokens)
        {
            if (tokens <= 0) return GetUsedToday();

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            if (_dailyUsage.Count > 4)
            {
                foreach (var oldDate in _dailyUsage.Keys)
                {
                    if (oldDate < today.AddDays(-1))
                    {
                        _dailyUsage.TryRemove(oldDate, out _);
                    }
                }
            }

            return _dailyUsage.AddOrUpdate(today, tokens, (_, existing) => existing + tokens);
        }
    }
}
