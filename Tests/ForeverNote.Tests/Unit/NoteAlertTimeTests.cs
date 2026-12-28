using ForeverNote.Services.Alerts;
using System.Globalization;

namespace ForeverNote.Tests.Unit;

public class NoteAlertTimeTests
{
    private static DateTime Utc(string text) => DateTime.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

    [Theory]
    [InlineData("1d", "2027-03-01 08:00", "2027-03-01 08:00", "2027-03-02 08:00")]
    // Missed ones are left out
    [InlineData("1d", "2027-03-01 08:00", "2027-03-05 09:00", "2027-03-06 08:00")]
    [InlineData("2w", "2027-03-01 08:00", "2027-03-02 08:00", "2027-03-15 07:00")]
    // The clock went forward on March 14: 9:00 in New York is 13:00 now, it was 14:00
    [InlineData("1d", "2027-03-13 14:00", "2027-03-13 14:00", "2027-03-14 13:00")]
    // And back on November 7
    [InlineData("1w", "2027-11-01 13:00", "2027-11-01 13:00", "2027-11-08 14:00")]
    // 2:30 at night doesn't exist on March 14
    [InlineData("1d", "2027-03-13 07:30", "2027-03-13 07:30", "2027-03-14 07:00")]
    // The 31st is the last day of a shorter month, and the 31st again after that
    [InlineData("1m", "2027-01-31 17:00", "2027-01-31 17:00", "2027-02-28 17:00")]
    [InlineData("1m", "2027-01-31 17:00", "2027-02-28 17:00", "2027-03-31 16:00")]
    [InlineData("1y", "2028-02-29 17:00", "2028-02-29 17:00", "2029-02-28 17:00")]
    [InlineData("1y", "2028-02-29 17:00", "2031-06-01 17:00", "2032-02-29 17:00")]
    public void Next(string repeat, string start, string after, string expected)
    {
        // The two weeks also go over the change of the clock
        Assert.Equal(Utc(expected), NoteAlertTime.GetNext(Utc(start), "America/New_York", repeat, Utc(after)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0d")]
    [InlineData("1x")]
    [InlineData("1d\n")]
    public void Once(string? repeat) => Assert.Null(NoteAlertTime.GetNext(Utc("2027-01-01"), "UTC", repeat!, Utc("2027-01-01")));
}
