using ForeverNote.Services.Alerts;
using System;
using System.Text.RegularExpressions;

namespace ForeverNote.Services.Projects
{
    /// <summary>
    /// How long a task rests after it was done: a number of hours, days, weeks, months or years, like 2w. 1m-31 is meant
    /// for the 31st, also after a shorter month. Except for the hours it is the same as in checklists, see NoteBody.
    /// </summary>
    public static class TaskRepeat
    {
        private static readonly Regex _repeat = new(@"^([1-9][0-9]?)(?:([hdw])|([my])(?:-(29|30|31))?)\z");

        public static bool IsValid(string repeat) => repeat != null && _repeat.IsMatch(repeat);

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

        public static int GetCount(string repeat) => IsValid(repeat) ? Parse(repeat).Count : 1;

        /// <summary>Like w, or empty</summary>
        public static string GetUnit(string repeat) => IsValid(repeat) ? Parse(repeat).Unit.ToString() : "";

        /// <summary>Like 2 weeks</summary>
        public static string Describe(string repeat)
        {
            if (!IsValid(repeat))
                return "";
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
            var (count, unit, _) = Parse(repeat);
            return unit == 'h' ? doneUtc.AddHours(count) : GetStart(Add(GetDay(doneUtc, timeZone), count, unit), timeZone);
        }

        /// <summary>
        /// The first date after today, also when some were missed. The same as getNext in due-dates.js.
        /// </summary>
        /// <returns>The repeat can be another one, to remember the day of the month. No date when it repeats by the hour.</returns>
        public static (DateOnly? DueOn, string Repeat) GetNext(DateOnly dueOn, string repeat, DateOnly today)
        {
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
