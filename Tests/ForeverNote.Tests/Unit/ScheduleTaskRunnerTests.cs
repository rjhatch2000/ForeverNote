using ForeverNote.Core.Domain.Tasks;
using ForeverNote.Services.Tasks;

namespace ForeverNote.Tests.Unit;

public class ScheduleTaskRunnerTests
{
    private const int DAY = 24 * 60;
    private static readonly DateTime _start = new(2026, 12, 27, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void A_task_that_never_ran_is_due()
    {
        Assert.True(ScheduleTaskRunner.GetNextRunUtc(new ScheduleTask { TimeInterval = DAY }) <= DateTime.UtcNow);
    }

    [Theory]
    // It succeeded
    [InlineData(DAY, 1, DAY)]
    [InlineData(0, 1, 1)]
    // It failed, or the app stopped halfway: again after an hour, or sooner when it runs more often than that
    [InlineData(DAY, null, 60)]
    [InlineData(DAY, -DAY, 60)]
    [InlineData(10, null, 10)]
    public void The_next_run_depends_on_the_last_one(int interval, int? successAfterMinutes, int expectedMinutes)
    {
        var task = new ScheduleTask
        {
            TimeInterval = interval,
            LastStartUtc = _start,
            LastSuccessUtc = successAfterMinutes == null ? null : _start.AddMinutes(successAfterMinutes.Value),
        };

        Assert.Equal(_start.AddMinutes(expectedMinutes), ScheduleTaskRunner.GetNextRunUtc(task));
    }
}
