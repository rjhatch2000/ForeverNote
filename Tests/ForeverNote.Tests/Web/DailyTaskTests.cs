using ForeverNote.Tests.Infrastructure;
using System.Net;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// Daily tasks, and the ones that wait. Has its own app, because the lists have the tasks of all tests.
/// </summary>
public class DailyTaskTests(OwnApp app) : IClassFixture<OwnApp>
{
    // Without the cookie of a browser, the time zone is the one of the server
    private static readonly DayOfWeek Today = DateTime.Now.DayOfWeek;
    private static readonly DayOfWeek Tomorrow = DateTime.Now.AddDays(1).DayOfWeek;

    private Task<T?> GetTask<T>(string id, string column) => app.Database.Get<T>($"select {column} from project_tasks where id = $1", id);

    private async Task<string> GetContent(string url) => (await app.Client.GetPage(url)).Split("class=\"app-content-header\"").Last();

    /// <returns>What is in the element with this id, up to the next card</returns>
    private async Task<string> GetCard(string url, string id)
    {
        var parts = (await GetContent(url)).Split($"id=\"{id}\"");
        return parts.Length == 1 ? "" : Regex.Split(parts[1][parts[1].IndexOf('>')..], "class=\"card[ \"]")[0];
    }

    private async Task SaveTask(string id, Dictionary<string, string> fields)
    {
        using var response = await app.Client.Post("/projects/tasks/save", new(fields) { ["id"] = id });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private async Task<string> AddDaily(string title, DayOfWeek? day = null, string projectId = "")
    {
        var id = await app.AddTask(title, projectId);
        var fields = new Dictionary<string, string> { ["projectId"] = projectId, ["repeatCount"] = "1", ["repeatUnit"] = "on", ["dueOn"] = "2031-01-01" };
        if (day != null)
            fields["days"] = day.ToString()!;
        await SaveTask(id, fields);
        return id;
    }

    private Task SetDone(string id, bool isDone = true) => app.SetTask(id, "setdone", "isDone", isDone ? "true" : "false");

    [Fact]
    public async Task A_daily_task_is_checked_for_the_day()
    {
        var title = NewName();
        using (var response = await app.Client.Post("/projects/tasks/add", new() { ["titles"] = title, ["isDaily"] = "true" }))
            Assert.StartsWith("/tasks/daily", response.Headers.Location!.ToString());
        var id = (await app.Database.Get<string>("select id from project_tasks where title = $1", title))!;

        Assert.Contains(title, await GetCard("/tasks/daily", "daily-tasks"));
        Assert.Contains(title, await GetCard("/", "daily-tasks"));
        // It has its own list
        Assert.DoesNotContain(title, await GetContent("/tasks"));

        await SetDone(id);
        // Still there, until tomorrow
        Assert.Matches($"id=\"task-{id}\"[^>]*checked=\"checked\"", await GetCard("/", "daily-tasks"));
        Assert.True(await GetTask<bool>(id, "ready_on_utc > now() and ready_on_utc <= now() + interval '25 hours'"));

        await app.Database.Execute("update project_tasks set ready_on_utc = now() where id = $1", id);
        var card = await GetCard("/tasks/daily", "daily-tasks");
        Assert.Contains(title, card);
        Assert.DoesNotMatch($"id=\"task-{id}\"[^>]*checked=\"checked\"", card);
    }

    [Fact]
    public async Task A_daily_task_for_another_day()
    {
        var title = NewName();
        var id = await AddDaily(title, Tomorrow);

        Assert.DoesNotContain(title, await GetCard("/tasks/daily", "daily-tasks"));
        Assert.Contains(title, await GetCard("/tasks/daily", "other-daily-tasks"));
        Assert.DoesNotContain(title, await GetContent("/"));

        await SaveTask(id, new() { ["repeatCount"] = "1", ["repeatUnit"] = "on", ["days"] = Today.ToString() });
        Assert.Contains(title, await GetCard("/", "daily-tasks"));
    }

    [Fact]
    public async Task A_daily_task_has_no_due_date()
    {
        var id = await AddDaily(NewName());
        Assert.Null(await GetTask<string>(id, "due_on::text"));
        Assert.Equal("on0123456", await GetTask<string>(id, "repeat"));

        await app.SetTask(id, "setdue", "dueOn", "2031-02-03");
        Assert.Null(await GetTask<string>(id, "due_on::text"));
    }

    [Fact]
    public async Task The_days_can_change_while_it_is_done()
    {
        var id = await AddDaily(NewName());
        await SetDone(id);
        await SaveTask(id, new() { ["repeatCount"] = "1", ["repeatUnit"] = "on", ["days"] = Today.ToString(), ["isDone"] = "true" });
        Assert.True(await GetTask<bool>(id, "ready_on_utc > now() + interval '5 days'"));

        await SetDone(id, false);
        Assert.Equal("on" + (int)Today, await GetTask<string>(id, "repeat"));
        Assert.Null(await GetTask<string>(id, "ready_on_utc::text"));
    }

    [Fact]
    public async Task Not_the_ones_of_a_project_on_hold()
    {
        var title = NewName();
        var projectId = await app.AddProject(NewName());
        _ = await AddDaily(title, projectId: projectId);
        Assert.Contains(title, await GetContent("/tasks/daily"));

        _ = await app.Client.Post("/projects/save", new() { ["id"] = projectId, ["name"] = "x", ["status"] = "OnHold" });
        Assert.DoesNotContain(title, await GetContent("/tasks/daily"));
    }

    [Fact]
    public async Task The_hat_has_the_ones_for_today()
    {
        var projectId = await app.AddProject(NewName());
        var id = await AddDaily(NewName(), Today, projectId);
        _ = await AddDaily(NewName(), Tomorrow, projectId);
        using var hat = await app.Client.Post("/hat/save", new() { ["name"] = NewName(), ["projectIds"] = projectId });
        var url = hat.Headers.Location!.ToString();

        Assert.Contains("1 task in this hat", await GetContent(url));
        await SetDone(id);
        Assert.Contains("0 tasks in this hat", await GetContent(url));
    }

    [Fact]
    public async Task Wait_and_stop_waiting()
    {
        var title = NewName();
        var id = await app.AddTask(title);
        await SaveTask(id, new() { ["isWaitingOn"] = "true", ["waitingFor"] = " The <plumber> ", ["dueOn"] = "2020-01-01" });

        foreach (var url in new[] { "/", "/tasks/waiting" })
        {
            var card = await GetCard(url, "waiting-tasks");
            Assert.Contains(title, card);
            Assert.Contains("on The &lt;plumber&gt;", card);
        }
        // Not twice on the Home page, although it is late
        Assert.Single(Regex.Matches(await GetContent("/"), $"id=\"task-{id}\""));
        Assert.Contains(title, await GetContent("/tasks"));

        // Another save doesn't start it again
        var since = await GetTask<DateTime>(id, "waiting_since_utc");
        await SaveTask(id, new() { ["isWaitingOn"] = "true", ["dueOn"] = "2020-01-01" });
        Assert.Equal(since, await GetTask<DateTime>(id, "waiting_since_utc"));

        using (var response = await app.Client.Post("/projects/tasks/stopwaiting", new() { ["id"] = id }))
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain(title, await GetContent("/tasks/waiting"));
        Assert.Contains(title, await GetCard("/", "due-tasks"));
        Assert.True(await GetTask<bool>(id, "not is_waiting_on and waiting_since_utc is null and waiting_for is null"));
    }

    [Fact]
    public async Task The_ones_that_wait_the_longest_are_first()
    {
        var titles = new[] { NewName("short"), NewName("long"), NewName("dated") };
        foreach (var title in titles)
            await SaveTask(await app.AddTask(title), new() { ["isWaitingOn"] = "true", ["dueOn"] = title == titles[2] ? "2031-01-01" : "" });
        await app.Database.Execute("update project_tasks set waiting_since_utc = now() - interval '9 days' where title = $1", titles[1]);

        var page = await GetContent("/tasks/waiting");
        Assert.Equal([titles[2], titles[1], titles[0]], titles.OrderBy(x => page.IndexOf(x)));
    }
}
