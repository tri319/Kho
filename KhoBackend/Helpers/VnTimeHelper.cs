namespace KhoBackend.Helpers
{
    /// <summary>
    /// Converts Vietnam local calendar dates (UTC+7 / Asia/Ho_Chi_Minh) to UTC query boundaries
    /// so orders created between 00:00-06:59 ICT are grouped and filtered on the right local day.
    /// </summary>
    public static class VnTimeHelper
    {
        private static readonly TimeSpan FixedVnOffset = TimeSpan.FromHours(7);

        public static DateTime ToUtcStartOfDay(DateTime localOrDate)
        {
            var localMidnight = DateTime.SpecifyKind(localOrDate.Date, DateTimeKind.Unspecified);
            return DateTime.SpecifyKind(localMidnight - FixedVnOffset, DateTimeKind.Utc);
        }

        public static DateTime ToUtcExclusiveEndOfDay(DateTime localOrDate)
            => ToUtcStartOfDay(localOrDate.Date.AddDays(1));

        public static DateTime ToVnDate(DateTime utcDateTime)
            => DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc).Add(FixedVnOffset).Date;

        public static DateTime TodayVn()
            => DateTime.UtcNow.Add(FixedVnOffset).Date;
    }
}
