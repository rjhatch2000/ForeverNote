using ForeverNote.Core.Domain.Projects;
using ForeverNote.Services.Projects;

namespace ForeverNote.Tests.Unit;

public class TaskReviewTests
{
    [Theory]
    [InlineData(6.0, false)]
    [InlineData(8.0, true)]
    [InlineData(300.0, true)]
    public void Due_after_a_week(double days, bool isDue)
    {
        var tasks = new[] { new ProjectTask { CreatedOnUtc = DateTime.UtcNow } };
        Assert.Equal(isDue, TaskReview.IsDue(DateTime.UtcNow.AddDays(-days), tasks, TimeZoneInfo.Utc));
        Assert.False(TaskReview.IsDue(DateTime.UtcNow.AddDays(-days), [], TimeZoneInfo.Utc));
    }

    [Fact]
    public void Due_on_the_same_day_of_the_week_also_when_it_is_earlier()
    {
        // At the end of that day
        var last = DateTime.UtcNow.Date.AddDays(-6).AddSeconds(-1);
        Assert.True(TaskReview.IsDue(last, [new ProjectTask()], TimeZoneInfo.Utc));
        Assert.False(TaskReview.IsDue(last.AddSeconds(2), [new ProjectTask()], TimeZoneInfo.Utc));
    }
}
