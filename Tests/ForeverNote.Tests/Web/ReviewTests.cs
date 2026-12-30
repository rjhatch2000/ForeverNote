using ForeverNote.Tests.Infrastructure;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// The weekly review. Has its own app, because the page is about everything.
/// </summary>
public class ReviewTests(OwnApp app) : IClassFixture<OwnApp>
{
    private static string Day(int days) => DateTime.UtcNow.AddDays(days).ToString("yyyy-MM-dd");

    private async Task<string> GetStep(string name, string query = "")
        => Regex.Match(await app.Client.GetPage($"/tasks/review{query}"), $"id=\"review-{name}\"(.*?)(id=\"review-|</section>)", RegexOptions.Singleline).Groups[1].Value;

    private Task Age(string id, int days) => app.Database.Execute($"update project_tasks set updated_on_utc = now() - interval '{days} days' where id = $1", id);

    private async Task<bool> HasHint() => (await app.Client.GetPage("/")).Contains("review-hint");

    // In one test, because the steps show the tasks of all tests
    [Fact]
    public async Task All_steps()
    {
        Assert.False(await HasHint());
        foreach (var step in new[] { "inbox", "dates", "waiting", "projects", "old", "unsorted" })
            Assert.Contains("fa-check", await GetStep(step));
        Assert.Contains("You did 0 tasks", await GetStep("done"));

        // Inbox
        _ = await app.AddNote(NewName());
        Assert.Contains("1 note in", await GetStep("inbox"));

        // Dates
        var (late, soon, far, waiting) = (await app.AddTask(NewName("late")), await app.AddTask(NewName("soon")), await app.AddTask(NewName("far")), await app.AddTask(NewName("waiting")));
        await app.SetTask(late, "setdue", "dueOn", Day(-10));
        await app.SetTask(soon, "setdue", "dueOn", Day(6));
        await app.SetTask(far, "setdue", "dueOn", Day(9));
        _ = await app.Client.Post("/projects/tasks/save", new() { ["id"] = waiting, ["dueOn"] = Day(-1), ["isWaitingOn"] = "true", ["waitingFor"] = "Sam" });
        var dates = await GetStep("dates");
        Assert.Contains(late, dates);
        Assert.Contains(soon, dates);
        Assert.DoesNotContain(far, dates);
        Assert.DoesNotContain(waiting, dates);
        Assert.Contains(waiting, await GetStep("waiting"));

        // Projects
        var (empty, allDone, stuck, busy) = (NewName("empty"), NewName("done"), NewName("stuck"), NewName("busy"));
        var (ongoing, resting, hold) = (NewName("ongoing"), NewName("resting"), NewName("hold"));
        _ = await app.AddProject(empty);
        var done = await app.AddTask(NewName("done"), await app.AddProject(allDone));
        await app.SetTask(done, "setdone", "isDone", "true");
        var stuckId = await app.AddProject(stuck);
        var stuckTask = await app.AddTask(NewName(), stuckId);
        _ = await app.Client.Post("/projects/tasks/save", new() { ["id"] = stuckTask, ["projectId"] = stuckId, ["isWaitingOn"] = "true" });
        _ = await app.AddTask(NewName(), await app.AddProject(busy));
        _ = await app.AddProject(ongoing, new() { ["isOngoing"] = "true" });
        var restingId = await app.AddProject(resting);
        var weekly = await app.AddTask(NewName("weekly"), restingId);
        _ = await app.Client.Post("/projects/tasks/save", new() { ["id"] = weekly, ["projectId"] = restingId, ["repeatCount"] = "1", ["repeatUnit"] = "w" });
        await app.SetTask(weekly, "setdone", "isDone", "true");
        _ = await app.AddProject(hold, new() { ["status"] = "OnHold" });
        var projects = await GetStep("projects");
        Assert.Matches($"{empty}</a> <small[^>]*>No tasks yet", projects);
        Assert.Matches($"{allDone}</a> <small[^>]*>Everything is done", projects);
        Assert.Matches($"{stuck}</a> <small[^>]*>Everything is waiting", projects);
        foreach (var name in new[] { busy, ongoing, resting })
            Assert.DoesNotContain(name, projects);
        Assert.Contains(hold, projects.Split("On hold:")[1]);

        // Done: also the earlier times of a repeating task, but not those of long ago
        Assert.Contains("You did 2 tasks", await GetStep("done"));
        foreach (var days in new[] { 2, 20 })
            await app.Database.Execute($"insert into task_completions (id, user_id, task_id, done_on_utc, created_on_utc, updated_on_utc, generic_attributes) select $2, user_id, $1, now() - interval '{days} days', now(), now(), generic_attributes from project_tasks where id = $1", weekly, NewName("c"));
        Assert.Contains("You did 3 tasks", await GetStep("done"));
        Assert.Contains(", 2 times", await GetStep("done"));

        // Old
        var (old, older, dated) = (await app.AddTask(NewName("old")), await app.AddTask(NewName("older")), far);
        await Age(old, 31);
        await Age(older, 50);
        await Age(dated, 50);
        await Age(waiting, 50);
        var ids = Regex.Matches(await GetStep("old"), "data-task-id=\"([^\"]*)\"").Select(x => x.Groups[1].Value);
        Assert.Equal([older, old], ids);
        _ = await app.Client.Post("/tasks/grid/change", new() { ["ids"] = older, ["field"] = "Reviewed", ["value"] = "true" });
        Assert.DoesNotContain(older, await GetStep("old"));
        for (var i = 0; i < 11; i++)
            await Age(await app.AddTask(NewName()), 40);
        Assert.Contains("Show 2 more", await GetStep("old"));
        Assert.Contains(old, await GetStep("old", "?isAll=true"));

        // As many as in the grid
        var count = Regex.Match(await GetStep("unsorted"), "(\\d+) without an effort").Groups[1].Value;
        Assert.Contains($"id=\"grid-count\">{count} tasks", await app.Client.GetPage("/tasks/grid?effort=None"));

        // The first review comes after a week
        Assert.False(await HasHint());
        await app.Database.Execute("update project_tasks set created_on_utc = now() - interval '8 days' where id = $1", old);
        Assert.True(await HasHint());
        using (await app.Client.Post("/tasks/review/finish", [])) { }
        Assert.False(await HasHint());
        Assert.Contains("You did 0 tasks", await GetStep("done"));
        Assert.Contains("Since your last review", await GetStep("done"));
    }
}
