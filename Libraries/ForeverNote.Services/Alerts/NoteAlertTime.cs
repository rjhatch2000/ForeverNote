using System;
using System.Text.RegularExpressions;

namespace ForeverNote.Services.Alerts
{
    /// <summary>
    /// When alerts go off, on the clock of the time zone they were made in
    /// </summary>
    public static class NoteAlertTime
    {
        // A number of days, weeks, months or years
        private static readonly Regex _repeat = new(@"^([1-9][0-9]?)([dwmy])\z");

        public static bool IsRepeat(string repeat) => repeat != null && _repeat.IsMatch(repeat);

        /// <summary>Like Every 2 weeks, or null</summary>
        public static string Describe(string repeat)
        {
            if (!IsRepeat(repeat))
                return null;
            var unit = repeat[^1] switch { 'd' => "day", 'w' => "week", 'm' => "month", _ => "year" };
            var count = int.Parse(repeat[..^1]);
            return count == 1 ? $"Every {unit}" : $"Every {count} {unit}s";
        }

        public static DateTime ToUtc(DateTime local, TimeZoneInfo timeZone)
        {
            local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
            // The clock skips this time when it goes forward
            while (timeZone.IsInvalidTime(local))
                local = local.AddMinutes(30);
            return TimeZoneInfo.ConvertTimeToUtc(local, timeZone);
        }

        /// <returns>The first time after another time, or null when it doesn't repeat</returns>
        public static DateTime? GetNext(DateTime startUtc, string timeZoneId, string repeat, DateTime afterUtc)
        {
            if (!IsRepeat(repeat))
                return null;
            var timeZone = TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId ?? "", out var found) ? found : TimeZoneInfo.Utc;
            var start = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(startUtc, DateTimeKind.Utc), timeZone);
            var count = int.Parse(repeat[..^1]);
            for (var i = 1; ; i++)
            {
                var next = ToUtc(repeat[^1] switch
                {
                    'd' => start.AddDays(i * count),
                    'w' => start.AddDays(i * count * 7),
                    'm' => start.AddMonths(i * count),
                    _ => start.AddYears(i * count),
                }, timeZone);
                if (next > afterUtc)
                    return next;
            }
        }
    }
}
