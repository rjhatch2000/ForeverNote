using ForeverNote.Core.Domain.Projects;
using ForeverNote.Services.Projects;

namespace ForeverNote.Tests.Unit;

public class TaskBoardTests
{
    private static readonly Project _house = new() { Id = "house", Name = "House", Tags = ["Home"], Priority = TaskPriority.Urgent };
    private static readonly Project _garden = new() { Id = "garden", Name = "Garden", Tags = ["home", "outside"] };
    private static readonly Project _boat = new() { Id = "boat", Name = "Boat", Status = ProjectStatus.OnHold, Tags = ["outside"] };

    private static readonly ProjectTask[] _tasks =
    [
        new() { Title = "paint", ProjectId = "house" },
        new() { Title = "mow", ProjectId = "garden", IsToDo = true, Priority = TaskPriority.Next },
        new() { Title = "sail", ProjectId = "boat" },
        new() { Title = "call", ProjectId = "", Tags = ["phone"], Priority = TaskPriority.Now },
        new() { Title = "stretch", ProjectId = "", Repeat = TaskRepeat.EVERY_DAY },
        new() { Title = "old", ProjectId = "", CompletedOnUtc = DateTime.UtcNow.AddDays(-8) },
        new() { Title = "new", ProjectId = "", CompletedOnUtc = DateTime.UtcNow.AddDays(-6), Tags = ["phone"] },
    ];

    private static string Show(string[] projectIds, string[] tags)
    {
        var board = new TaskBoard(_tasks, [_house, _garden, _boat], projectIds, tags);
        return string.Join(" | ", board.Columns.Where(x => x.Tasks.Count > 0).Select(x => $"{x.Stage}: {string.Join(", ", x.Tasks.Select(y => y.Title))}"));
    }

    [Fact]
    public void Everything_that_is_active()
    {
        // The priority of the project counts for "paint"
        Assert.Equal("Later: paint, call | ToDo: mow | Done: new", Show([], []));
    }

    [Theory]
    [InlineData("house", "", "Later: paint")]
    [InlineData("house,garden", "", "Later: paint | ToDo: mow")]
    [InlineData("none", "", "Later: call | Done: new")]
    [InlineData("boat", "", "Later: sail")]
    [InlineData("", "HOME", "Later: paint | ToDo: mow")]
    [InlineData("", "outside", "ToDo: mow")]
    [InlineData("", "outside,phone", "Later: call | ToDo: mow | Done: new")]
    [InlineData("house", "outside", "")]
    [InlineData("boat,garden", "outside", "Later: sail | ToDo: mow")]
    // What is gone doesn't make the board empty
    [InlineData("gone", "nothing", "Later: paint, call | ToDo: mow | Done: new")]
    [InlineData("gone,house", "", "Later: paint")]
    public void Filter(string projectIds, string tags, string expected)
    {
        Assert.Equal(expected, Show(projectIds.Split(',', StringSplitOptions.RemoveEmptyEntries), tags.Split(',', StringSplitOptions.RemoveEmptyEntries)));
    }

    [Fact]
    public void Stages()
    {
        var now = DateTime.UtcNow;
        Assert.Equal(TaskStage.Later, TaskBoard.GetStage(new()));
        Assert.Equal(TaskStage.ToDo, TaskBoard.GetStage(new() { IsToDo = true }));
        Assert.Equal(TaskStage.Doing, TaskBoard.GetStage(new() { IsToDo = true, StartedOnUtc = now }));
        Assert.Equal(TaskStage.Waiting, TaskBoard.GetStage(new() { StartedOnUtc = now, IsWaitingOn = true }));
        Assert.Equal(TaskStage.Done, TaskBoard.GetStage(new() { IsWaitingOn = true, CompletedOnUtc = now }));
    }
}
