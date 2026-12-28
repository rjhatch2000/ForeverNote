using ForeverNote.Services.Projects;
using System.Globalization;

namespace ForeverNote.Tests.Unit;

public class TaskRepeatTests
{
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");

    private static DateTime Utc(string text) => DateTime.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);

    [Theory]
    [InlineData(1, "h", "1 hour")]
    [InlineData(2, "w", "2 weeks")]
    [InlineData(12, "m", "12 months")]
    [InlineData(1, "", "")]
    [InlineData(0, "d", "")]
    [InlineData(100, "d", "")]
    [InlineData(1, "x", "")]
    public void Create_and_describe(int count, string unit, string expected)
    {
        Assert.Equal(expected, TaskRepeat.Describe(TaskRepeat.Create(count, unit)));
    }

    // The clock there is 5 hours behind, or 4 in the summer, from 2027-03-14 on
    [Theory]
    [InlineData("2027-01-10 23:30", "5h", "2027-01-11 04:30")]
    [InlineData("2027-01-11 03:00", "1d", "2027-01-11 05:00")] // The 10th at 22:00 there
    [InlineData("2027-01-11 15:00", "1d", "2027-01-12 05:00")]
    [InlineData("2027-03-10 15:00", "1w", "2027-03-17 04:00")]
    [InlineData("2027-01-31 15:00", "1m", "2027-02-28 05:00")]
    [InlineData("2027-01-31 15:00", "2y", "2029-01-31 05:00")]
    public void GetReady_is_the_start_of_a_day_except_after_hours(string done, string repeat, string expected)
    {
        Assert.Equal(Utc(expected), TaskRepeat.GetReady(Utc(done), repeat, NewYork));
    }

    // The same as in the browser, see ChecklistTests
    [Theory]
    [InlineData("2026-12-27", "2026-12-27", "1d", "2026-12-28 1d")]
    [InlineData("2026-12-27", "2026-12-20", "1w", "2027-01-03 1w")]
    [InlineData("2027-01-31", "2027-01-31", "1m", "2027-02-28 1m-31")]
    [InlineData("2027-02-28", "2027-02-28", "1m-31", "2027-03-31 1m")]
    [InlineData("2028-02-29", "2028-02-29", "1y", "2029-02-28 1y-29")]
    [InlineData("2026-12-27", "2027-01-05", "1w", "2027-01-12 1w")]
    [InlineData("2026-12-27", "2026-12-27", "4h", " 4h")]
    public void GetNext_is_the_first_date_after_today(string today, string dueOn, string repeat, string expected)
    {
        var next = TaskRepeat.GetNext(DateOnly.Parse(dueOn, CultureInfo.InvariantCulture), repeat, DateOnly.Parse(today, CultureInfo.InvariantCulture));
        Assert.Equal(expected, $"{next.DueOn:yyyy-MM-dd} {next.Repeat}");
    }
}
