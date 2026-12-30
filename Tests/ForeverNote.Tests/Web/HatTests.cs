using ForeverNote.Tests.Infrastructure;
using System.Net;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// Repeating tasks, and drawing one. Has its own app, because a hat without choices has the tasks of all tests.
/// </summary>
public class HatTests(OwnApp app) : IClassFixture<OwnApp>
{
    private Task<T?> GetTask<T>(string id, string column) => app.Database.Get<T>($"select {column} from project_tasks where id = $1", id);

    private async Task<string> GetList(string url) => (await app.Client.GetPage(url)).Split("class=\"app-content-header\"").Last();

    private async Task SaveTask(string id, Dictionary<string, string> fields)
    {
        using var response = await app.Client.Post("/projects/tasks/save", new(fields) { ["id"] = id });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private Task SetDone(string id, bool isDone = true) => app.SetTask(id, "setdone", "isDone", isDone ? "true" : "false");

    private Task EndRest(string id) => app.Database.Execute("update project_tasks set ready_on_utc = now() where id = $1", id);

    private async Task<string> AddHat(string projectId, params (string Name, string Value)[] fields)
    {
        var values = new Dictionary<string, string> { ["name"] = NewName("hat"), ["projectIds"] = projectId };
        foreach (var (name, value) in fields)
            values[name] = value;
        using var response = await app.Client.Post("/hat/save", values);
        return response.Headers.Location!.ToString().Split('/').Last();
    }

    private async Task<int> GetCount(string hatId) => int.Parse(Regex.Match(await GetList($"/hat/{hatId}"), "id=\"hat-count\">(\\d+) ").Groups[1].Value);

    private async Task<string> GetDrawn(string hatId) => Regex.Match(await GetList($"/hat/{hatId}"), "id=\"hat-task\"[^>]*data-task-id=\"([^\"]*)\"").Groups[1].Value;

    private async Task<string> Post(string action, string hatId, string name = "x", string value = "")
    {
        using var response = await app.Client.Post($"/hat/{action}", new() { ["id"] = hatId, [name] = value });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return await GetDrawn(hatId);
    }

    [Fact]
    public async Task A_repeating_task_rests_and_comes_back()
    {
        var title = NewName();
        var projectId = await app.AddProject(NewName(), new() { ["isOngoing"] = "true" });
        var id = await app.AddTask(title, projectId);
        await SaveTask(id, new() { ["projectId"] = projectId, ["repeatCount"] = "2", ["repeatUnit"] = "d" });

        await SetDone(id);
        Assert.DoesNotContain(title, await GetList("/tasks"));
        var page = await GetList($"/projects/{projectId}");
        Assert.Contains("task-back", page);
        Assert.Contains("0 open, 1 done", page);
        Assert.True(await GetTask<bool>(id, "ready_on_utc > now() + interval '23 hours' and ready_on_utc < now() + interval '49 hours'"));

        await EndRest(id);
        Assert.Contains(title, await GetList("/tasks"));
        Assert.Contains("1 open, 1 done", await GetList($"/projects/{projectId}"));
        Assert.True(await GetTask<bool>(id, "completed_on_utc is null and ready_on_utc is null"));

        await SetDone(id);
        Assert.Contains("0 open, 2 done", await GetList($"/projects/{projectId}"));
        Assert.Contains("Done 2 times", await GetList($"/projects/tasks/{id}"));
        // It wasn't done after all
        await SetDone(id, false);
        Assert.Contains("Done 1 time<", await GetList($"/projects/tasks/{id}"));

        _ = await app.Client.Post("/projects/tasks/delete", new() { ["id"] = id });
        _ = await app.Client.Post("/trash/DeleteTaskForever", new() { ["id"] = id });
        Assert.Equal(0L, await app.Database.Get<long>("select count(*) from task_completions where task_id = $1", id));
    }

    [Fact]
    public async Task A_repeating_task_with_a_date_gets_its_next_one()
    {
        var id = await app.AddTask(NewName());
        await SaveTask(id, new() { ["dueOn"] = "2031-01-31", ["repeatCount"] = "1", ["repeatUnit"] = "m" });
        Task<string?> Get() => GetTask<string>(id, "concat_ws(' ', due_on, repeat, to_char(ready_on_utc at time zone 'UTC', 'YYYY-MM-DD HH24:MI'))");

        using (await app.Client.Post("/projects/tasks/setdone", new() { ["id"] = id, ["isDone"] = "true", ["timeZone"] = "America/New_York" }))
            Assert.Equal("2031-02-28 1m-31 2031-02-28 05:00", await Get());

        // Saving the form as it is changes nothing
        await SaveTask(id, new() { ["dueOn"] = "2031-02-28", ["repeatCount"] = "1", ["repeatUnit"] = "m", ["isDone"] = "true", ["timeZone"] = "UTC" });
        Assert.Equal("2031-02-28 1m-31 2031-02-28 00:00", await Get());

        await SetDone(id, false);
        Assert.Equal("2031-01-31 1m", await Get());

        // Another date while it rests
        await SetDone(id);
        using (await app.Client.Post("/projects/tasks/setdue", new() { ["id"] = id, ["dueOn"] = "2032-05-06", ["timeZone"] = "UTC" }))
            Assert.Equal("2032-05-06 1m 2032-05-06 00:00", await Get());

        // Not repeating anymore: it is just done
        await SaveTask(id, new() { ["dueOn"] = "2032-05-06", ["isDone"] = "true" });
        Assert.Equal("2032-05-06", await Get());
        Assert.True(await GetTask<bool>(id, "completed_on_utc is not null"));
    }

    [Fact]
    public async Task The_line_of_a_note_opens_again_with_its_task()
    {
        var (noteId, id) = await app.AddLinkedLine(NewName("line"));
        await SaveTask(id, new() { ["repeatCount"] = "1", ["repeatUnit"] = "h", ["isDone"] = "true" });
        Assert.Contains("checked", await app.GetNote<string>(noteId, "body"));
        var updatedOn = await app.GetNote<DateTime>(noteId, "updated_on_utc");

        await EndRest(id);
        _ = await app.Client.GetPage("/tags");

        Assert.DoesNotContain("checked", await app.GetNote<string>(noteId, "body"));
        // Nobody wrote in it
        Assert.Equal(updatedOn, await app.GetNote<DateTime>(noteId, "updated_on_utc"));
    }

    [Fact]
    public async Task What_is_in_a_hat()
    {
        var projectId = await app.AddProject(NewName(), new() { ["priority"] = "Next", ["isReward"] = "true" });
        _ = await app.AddTask(NewName(), projectId);
        _ = await app.AddTask(NewName(), projectId, "Urgent", "XS");
        _ = await app.AddTask(NewName(), projectId, "Urgent", "XL");
        var marked = await app.AddTask(NewName(), projectId, "Soon");
        await SaveTask(marked, new() { ["projectId"] = projectId, ["priority"] = "Soon", ["isToDo"] = "true", ["repeatCount"] = "1", ["repeatUnit"] = "h" });
        var waiting = await app.AddTask(NewName(), projectId);
        await SaveTask(waiting, new() { ["projectId"] = projectId, ["isWaitingOn"] = "true" });
        await SetDone(await app.AddTask(NewName(), projectId));

        Assert.Equal(4, await GetCount(await AddHat(projectId)));
        Assert.Equal(2, await GetCount(await AddHat(projectId, ("priorities", "Urgent"))));
        // The one without a priority has that of its project
        Assert.Equal(1, await GetCount(await AddHat(projectId, ("priorities", "Next"))));
        Assert.Equal(0, await GetCount(await AddHat(projectId, ("priorities", "None"))));
        Assert.Equal(1, await GetCount(await AddHat(projectId, ("efforts", "XS"))));
        Assert.Equal(1, await GetCount(await AddHat(projectId, ("isToDo", "true"))));
        Assert.Equal(3, await GetCount(await AddHat(projectId, ("isToDo", "false"))));
        Assert.Equal(4, await GetCount(await AddHat(projectId, ("isReward", "true"))));
        Assert.Equal(0, await GetCount(await AddHat(projectId, ("isReward", "false"))));
        Assert.Equal(1, await GetCount(await AddHat(projectId, ("isRepeating", "true"))));

        var hatId = await AddHat(projectId, ("isRepeating", "true"));
        await SetDone(marked);
        Assert.Equal(0, await GetCount(hatId));
        Assert.Contains("and 1 that rests", await GetList($"/hat/{hatId}"));

        // The tasks of a project on hold are in no hat
        var all = await AddHat(projectId);
        _ = await app.Client.Post("/projects/save", new() { ["id"] = projectId, ["name"] = "x", ["status"] = "OnHold" });
        var page = await GetList($"/hat/{all}");
        Assert.Contains("0 tasks", page);
        Assert.DoesNotContain("hat-resting", page);
    }

    [Fact]
    public async Task Skip_shows_all_of_them_before_one_comes_back()
    {
        var projectId = await app.AddProject(NewName());
        var ids = new List<string>();
        for (var i = 0; i < 5; i++)
            ids.Add(await app.AddTask(NewName(), projectId));
        var hatId = await AddHat(projectId);

        var drawn = new List<string> { await Post("draw", hatId) };
        // It stays until it is done or skipped
        Assert.Equal(drawn[0], await GetDrawn(hatId));
        for (var i = 1; i < 15; i++)
            drawn.Add(await Post("draw", hatId, "isSkip", "true"));

        Assert.Equal(ids.Order(), drawn.Take(5).Order());
        // Never the same one twice in a row
        Assert.All(drawn.Zip(drawn.Skip(1)), x => Assert.NotEqual(x.First, x.Second));
    }

    [Fact]
    public async Task It_is_drawn_at_random()
    {
        var projectId = await app.AddProject(NewName());
        for (var i = 0; i < 8; i++)
            _ = await app.AddTask(NewName(), projectId);
        var hatId = await AddHat(projectId);

        var drawn = new HashSet<string>();
        // The chance that these are all the same is 1 in 8 to the power of 19
        for (var i = 0; i < 20; i++)
            _ = drawn.Add(await Post("draw", hatId));
        Assert.True(drawn.Count > 1);
    }

    [Fact]
    public async Task Done_draws_the_next_one_and_can_be_undone()
    {
        var projectId = await app.AddProject(NewName());
        var (noteId, first) = await app.AddLinkedLine(NewName("line"), projectId);
        var hatId = await AddHat(projectId);
        Assert.Equal(first, await Post("draw", hatId));
        var second = await app.AddTask(NewName(), projectId);

        Assert.Equal(second, await Post("done", hatId, "taskId", first));
        Assert.Contains("checked", await app.GetNote<string>(noteId, "body"));
        Assert.Contains("id=\"hat-done\"", await GetList($"/hat/{hatId}?done={first}"));

        Assert.Equal(first, await Post("undo", hatId, "taskId", first));
        Assert.DoesNotContain("checked", await app.GetNote<string>(noteId, "body"));
        Assert.DoesNotContain("id=\"hat-done\"", await GetList($"/hat/{hatId}?done={first}"));

        _ = await Post("done", hatId, "taskId", first);
        Assert.Equal("", await Post("done", hatId, "taskId", second));
        Assert.Contains("This hat is empty", await GetList($"/hat/{hatId}"));
    }

    [Fact]
    public async Task Make_change_and_delete_a_hat()
    {
        var projectId = await app.AddProject("Garden");
        var hatId = await AddHat(projectId, ("priorities", "Now"), ("isToDo", "true"));
        Assert.Contains("Priority Now; to do; Garden", await GetList($"/hat/{hatId}"));
        using (var last = await app.Client.Get("/hat"))
            Assert.Equal($"/hat/{hatId}", last.Headers.Location!.ToString());
        Assert.Equal(2, Regex.Count(await GetList($"/hat/{hatId}/edit"), "checked=\"checked\""));

        _ = await app.Client.Post("/hat/save", new() { ["id"] = hatId, ["name"] = "Loose", ["projectIds"] = "none" });
        var page = await GetList($"/hat/{hatId}");
        Assert.Contains("Loose", page);
        Assert.Contains("No project", page);

        _ = await app.Client.Post("/hat/delete", new() { ["id"] = hatId });
        using var gone = await app.Client.Get($"/hat/{hatId}");
        Assert.Equal(HttpStatusCode.Redirect, gone.StatusCode);
        using var other = await app.Client.Get("/hat");
        _ = await app.Client.GetPage(other.Headers.Location!.ToString());
    }
}
