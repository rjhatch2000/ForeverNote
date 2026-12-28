using ForeverNote.Services.Alerts;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ForeverNote.Services.Projects
{
    /// <summary>
    /// How long a task rests after it was done: a number of hours, days, weeks, months or years, like 2w. 1m-31 is meant
    /// for the 31st, also after a shorter month. Except for the hours it is the same as in checklists, see NoteBody.
    /// Or for a daily task the days of the week that it is for, like on135 for Monday, Wednesday and Friday. It has no due date.
    /// </summary>
    public static class TaskRepeat
    {
        private static readonly Regex _repeat = new(@"^([1-9][0-9]?)(?:([hdw])|([my])(?:-(29|30|31))?)\z");

        public const string DAILY = "on";
        public const string EVERY_DAY = DAILY + "0123456";

        private static readonly Regex _daily = new("^on(?=.)0?1?2?3?4?5?6?\\z");

        /// <param name="days">None for every day</param>
        public static string CreateDaily(IEnumerable<DayOfWeek> days)
        {
            var repeat = DAILY + string.Concat(days.Where(Enum.IsDefined).Distinct().Order().Select(x => (int)x));
            return repeat == DAILY ? EVERY_DAY : repeat;
        }

        public static bool IsDaily(string repeat) => repeat != null && _daily.IsMatch(repeat);

        /// <summary>Whether it is a daily task for this day of the week</summary>
        public static bool IsOn(string repeat, DayOfWeek day) => IsDaily(repeat) && repeat.Contains((char)('0' + day));

        public static bool IsValid(string repeat) => repeat != null && (_repeat.IsMatch(repeat) || IsDaily(repeat));

        /// <returns>Null when it doesn't repeat</returns>
        public static string Create(int count, string unit)
        {
            var repeat = $"{count}{unit}";
            return IsValid(repeat) ? repeat : null;
        }

        private static (int Count, char Unit, int? Day) Parse(string repeat)
        {
            var match = _repeat.Match(repeat);
            return (int.Parse(match.Groups[1].Value), (match.Groups[2].Value + match.Groups[3].Value)[0], match.Groups[4].Success ? int.Parse(match.Groups[4].Value) : null);
        }

        public static int GetCount(string repeat) => IsValid(repeat) && !IsDaily(repeat) ? Parse(repeat).Count : 1;

        /// <summary>Like w, or on for a daily task, or empty</summary>
        public static string GetUnit(string repeat) => IsDaily(repeat) ? DAILY : IsValid(repeat) ? Parse(repeat).Unit.ToString() : "";

        /// <summary>Like 2 weeks, or Mon, Wed</summary>
        public static string Describe(string repeat)
        {
            if (!IsValid(repeat))
                return "";
            if (IsDaily(repeat))
            {
                return repeat[DAILY.Length..] switch
                {
                    "0123456" => "Every day",
                    "12345" => "Weekdays",
                    "06" => "Weekends",
                    var days => string.Join(", ", days.Select(x => ((DayOfWeek)(x - '0')).ToString()[..3])),
                };
            }
            var (count, unit, _) = Parse(repeat);
            var name = unit switch { 'h' => "hour", 'd' => "day", 'w' => "week", 'm' => "month", _ => "year" };
            return $"{count} {name}{(count == 1 ? "" : "s")}";
        }

        /// <returns>The one of the server when it isn't known</returns>
        public static TimeZoneInfo FindTimeZone(string id) => TimeZoneInfo.TryFindSystemTimeZoneById(id ?? "", out var timeZone) ? timeZone : TimeZoneInfo.Local;

        public static DateOnly GetDay(DateTime utc, TimeZoneInfo timeZone)
        {
            return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), timeZone));
        }

        public static DateTime GetStart(DateOnly day, TimeZoneInfo timeZone) => NoteAlertTime.ToUtc(day.ToDateTime(TimeOnly.MinValue), timeZone);

        /// <summary>
        /// The end of the rest. Except after hours that is the start of a day: what was done in the evening is back in the morning.
        /// </summary>
        public static DateTime GetReady(DateTime doneUtc, string repeat, TimeZoneInfo timeZone)
        {
            if (IsDaily(repeat))
            {
                var day = GetDay(doneUtc, timeZone).AddDays(1);
                while (!IsOn(repeat, day.DayOfWeek))
                    day = day.AddDays(1);
                return GetStart(day, timeZone);
            }

            var (count, unit, _) = Parse(repeat);
            return unit == 'h' ? doneUtc.AddHours(count) : GetStart(Add(GetDay(doneUtc, timeZone), count, unit), timeZone);
        }

        /// <summary>
        /// The first date after today, also when some were missed. The same as getNext in due-dates.js.
        /// </summary>
        /// <returns>The repeat can be another one, to remember the day of the month. No date when it repeats by the hour, or for a daily task.</returns>
        public static (DateOnly? DueOn, string Repeat) GetNext(DateOnly dueOn, string repeat, DateOnly today)
        {
            if (IsDaily(repeat))
                return (null, repeat);

            var (count, unit, day) = Parse(repeat);
            if (unit == 'h')
                return (null, repeat);

            var meantDay = day ?? dueOn.Day;
            for (var i = 1; ; i++)
            {
                var next = Add(dueOn, i * count, unit);
                if (unit is 'd' or 'w')
                {
                    if (next > today)
                        return (next, repeat);
                    continue;
                }
                next = new DateOnly(next.Year, next.Month, Math.Min(meantDay, DateTime.DaysInMonth(next.Year, next.Month)));
                if (next > today)
                    return (next, $"{count}{unit}" + (next.Day < meantDay ? $"-{meantDay}" : ""));
            }
        }

        private static DateOnly Add(DateOnly date, int count, char unit) => unit switch
        {
            'd' => date.AddDays(count),
            'w' => date.AddDays(count * 7),
            'm' => date.AddMonths(count),
            _ => date.AddYears(count),
        };
    }
}
