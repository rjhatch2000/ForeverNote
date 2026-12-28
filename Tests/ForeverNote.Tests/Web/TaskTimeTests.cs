using ForeverNote.Tests.Infrastructure;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// The tasks that fit in some minutes. Has its own app, because the page has the tasks of all tests.
/// </summary>
public class TaskTimeTests(OwnApp app) : IClassFixture<OwnApp>
{
    private Task<string> GetPage(string query) => app.Client.GetPage($"/tasks/time?{query}");

    private async Task<string[]> GetIds(string query)
        => Regex.Matches((await GetPage(query)).Split("id=\"time-tasks\"").ElementAtOrDefault(1) ?? "", "data-task-id=\"([^\"]*)\"").Select(x => x.Groups[1].Value).ToArray();

    // In one test, because every task is in the lists of the others
    [Fact]
    public async Task What_fits_and_in_which_order()
    {
        Assert.Contains("No task fits in 15 min.", await GetPage(""));
        Assert.DoesNotContain("home-time", await app.Client.GetPage("/"));

        var urgent = await app.AddProject(NewName(), new() { ["priority"] = "Urgent" });
        var onHold = await app.AddProject(NewName(), new() { ["status"] = "OnHold" });
        var unknown = await app.AddTask(NewName());
        Assert.Contains("1 task has no effort yet", await GetPage(""));
        Assert.DoesNotContain("home-time", await app.Client.GetPage("/"));

        var soonXxs = await app.AddTask(NewName(), priority: "Soon", effort: "XXS");
        var soonXs = await app.AddTask(NewName(), priority: "Soon", effort: "XS");
        var nowXxs = await app.AddTask(NewName(), priority: "Now", effort: "XXS");
        var ofUrgent = await app.AddTask(NewName(), urgent, effort: "XXS");
        var late = await app.AddTask(NewName(), priority: "Deferred", effort: "XXS");
        await app.SetTask(late, "setdue", "dueOn", "2020-01-02");
        var small = await app.AddTask(NewName(), priority: "Backlog", effort: "S");
        await app.SetTask(small, "setdue", "dueOn", "2099-01-02");
        var daily = await app.AddTask(NewName(), priority: "Now", effort: "XS");
        _ = await app.Client.Post("/projects/tasks/save", new() { ["id"] = daily, ["priority"] = "Now", ["effort"] = "XS", ["repeatCount"] = "1", ["repeatUnit"] = "on", ["days"] = "" });
        await app.Database.Execute("update project_tasks set repeat = 'on0123456' where id = $1", daily);

        // These can't be done now
        _ = await app.AddTask(NewName(), onHold, effort: "XXS");
        var waiting = await app.AddTask(NewName(), effort: "XXS");
        await app.Database.Execute("update project_tasks set is_waiting_on = true where id = $1", waiting);
        var done = await app.AddTask(NewName(), effort: "XXS");
        await app.SetTask(done, "setdone", "isDone", "true");

        Assert.Equal([daily, late, ofUrgent, nowXxs, soonXs, soonXxs], await GetIds(""));
        Assert.Equal([late, ofUrgent, nowXxs, soonXxs], await GetIds("minutes=5"));
        Assert.Equal([late, ofUrgent, nowXxs, soonXxs], await GetIds("minutes=14"));
        Assert.Equal(small, (await GetIds("minutes=30")).Last());
        Assert.Empty(await GetIds("minutes=-1"));
        Assert.DoesNotContain(unknown, await GetIds("minutes=240"));
        Assert.Contains("home-time", await app.Client.GetPage("/"));

        // Only the best ones
        for (var i = 0; i < 6; i++)
            _ = await app.AddTask(NewName(), effort: "XXS");
        Assert.Equal(10, (await GetIds("")).Length);
        Assert.Contains("Show 2 more", await GetPage(""));
        Assert.Equal(12, (await GetIds("isAll=true")).Length);
    }
}
