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
    public void Projects_inside_others()
    {
        var home = new Project { Id = "home", Name = "Home", Tags = ["family"], Priority = TaskPriority.Now };
        var room = new Project { Id = "room", Name = "Room", ParentId = "home", Tags = ["paint"] };
        var wall = new Project { Id = "wall", Name = "Wall", ParentId = "room", Priority = TaskPriority.Backlog };
        var attic = new Project { Id = "attic", Name = "Attic", ParentId = "home", Status = ProjectStatus.OnHold };
        var box = new Project { Id = "box", Name = "Box", ParentId = "attic" };
        Project[] projects = [wall, box, attic, room, home];
        ProjectTree.Link(projects);
        ProjectTask[] tasks = projects.Select(x => new ProjectTask { Title = x.Id, ProjectId = x.Id }).ToArray();
        string Show(string[] ids, params string[] tags) => string.Join(", ", new TaskBoard(tasks, projects, ids, tags).Columns[0].Tasks.Select(x => x.Title).Order());

        Assert.Equal("home, room, wall", Show([]));
        Assert.Equal("home, room, wall", Show(["home"]));
        Assert.Equal("room, wall", Show(["room"]));
        // On hold, but it was chosen itself
        Assert.Equal("attic, box", Show(["attic"]));
        Assert.Equal("room, wall", Show([], "paint"));
        Assert.Equal("home, room, wall", Show([], "FAMILY"));
        Assert.Equal("Home / Room / Wall", wall.PathName);
        Assert.Equal((TaskPriority.Backlog, TaskPriority.Now), (wall.PathPriority, room.PathPriority));
        Assert.Equal(["home", "room", "wall", "attic", "box"], ProjectTree.Flatten([home, room, attic, wall, box]).Select(x => x.Id));
    }

    [Fact]
    public void A_project_is_never_inside_itself()
    {
        Project[] projects = [new() { Id = "a", ParentId = "b" }, new() { Id = "b", ParentId = "a" }, new() { Id = "c", ParentId = "c" }, new() { Id = "d", ParentId = "gone" }];
        ProjectTree.Link(projects);
        Assert.Equal(4, ProjectTree.Flatten(projects).Count);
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
