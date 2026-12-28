using ForeverNote.Tests.Infrastructure;
using System.Net;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// The table to change many tasks. The parts that need JavaScript are in Browser/TaskGridPageTests.
/// </summary>
public class TaskGridTests(App app)
{
    private Task<T?> GetTask<T>(string id, string column) => app.Database.Get<T>($"select {column} from project_tasks where id = $1", id);

    private async Task<(HttpStatusCode Status, string Message, string UndoId)> Post(string action, Dictionary<string, string> values)
    {
        using var response = await app.Client.Post($"/tasks/grid/{action}", values);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        return (response.StatusCode, Regex.Match(html, "data-message=\"([^\"]*)\"").Groups[1].Value, Regex.Match(html, "data-undo-id=\"([^\"]*)\"").Groups[1].Value);
    }

    private Task<(HttpStatusCode Status, string Message, string UndoId)> Change(string field, string value, params string[] ids)
        => Post("change", new() { ["ids"] = string.Join(",", ids), ["field"] = field, ["value"] = value, ["timeZone"] = "UTC" });

    private async Task Undo(string undoId) => Assert.Equal(HttpStatusCode.OK, (await Post("undo", new() { ["undoId"] = undoId })).Status);

    private async Task<string[]> GetIds(string query)
    {
        var ids = Regex.Match(await app.Client.GetPage($"/tasks/grid?{query}"), "data-ids=\"([^\"]*)\"").Groups[1].Value;
        return ids == "" ? [] : ids.Split(',');
    }

    [Fact]
    public async Task Tags_of_many_tasks()
    {
        var (home, phone) = ($"Home{Guid.NewGuid():N}", $"phone{Guid.NewGuid():N}");
        var (a, b) = (await app.AddTask(NewName()), await app.AddTask(NewName()));
        async Task<string> Get() => await GetTask<string>(a, "array_to_string(tags, ',')") + " " + await GetTask<string>(b, "array_to_string(tags, ',')");

        _ = await Change("Tags", $"#{home}, x", a);
        Assert.Equal($"{home},x ", await Get());
        // Not twice, and written in the same way
        var (_, message, undoId) = await Change("AddTags", $"{home.ToLowerInvariant()}, {phone}", a, b);
        Assert.Equal("2 tasks changed.", message);
        Assert.Equal($"{home},x,{phone} {home},{phone}", await Get());
        await Undo(undoId);
        Assert.Equal($"{home},x ", await Get());

        _ = await Change("AddTags", home, b);
        _ = await Change("RemoveTags", $"{home.ToUpperInvariant()}, other", a, b);
        Assert.Equal("x ", await Get());
        Assert.Equal(HttpStatusCode.BadRequest, (await Change("AddTags", " , ", a)).Status);
        // One task can write its own tag in another way, and lose all of them
        _ = await Change("Tags", home, a);
        _ = await Change("Tags", home.ToUpperInvariant(), a);
        Assert.Equal($"{home.ToUpperInvariant()} ", await Get());
        Assert.Equal([a], await GetIds($"text={home}"));
        _ = await Change("Tags", "", a);
        Assert.Equal(" ", await Get());
    }

    [Fact]
    public async Task Filter_and_sort()
    {
        var projectId = await app.AddProject(NewName());
        var a = await app.AddTask(NewName("Beta"), projectId, "Urgent", "XL");
        var b = await app.AddTask(NewName("alpha"), projectId, "Backlog", "XS");
        var c = await app.AddTask(NewName("Gamma"), projectId);
        await app.SetTask(b, "setdue", "dueOn", "2031-01-02");
        var done = await app.AddTask(NewName("done"), projectId);
        await app.SetTask(done, "setdone", "isDone", "true");
        var p = $"project={projectId}";

        // Without a priority, it comes before the backlog
        Assert.Equal([a, c, b], await GetIds(p));
        Assert.Equal([done], await GetIds($"{p}&state=Done"));
        Assert.Equal(4, (await GetIds($"{p}&state=All")).Length);
        Assert.Equal([a], await GetIds($"{p}&priority=Urgent"));
        Assert.Equal([c], await GetIds($"{p}&priority=None"));
        Assert.Equal([b], await GetIds($"{p}&effort=XS"));
        Assert.Equal([b], await GetIds($"{p}&kind=Dated"));
        Assert.Empty(await GetIds($"{p}&kind=Daily"));
        Assert.Equal([c], await GetIds($"{p}&text=GAMMA%20Gam"));
        Assert.DoesNotContain(a, await GetIds("project=none"));

        Assert.Equal([b, a, c], await GetIds($"{p}&sort=Title"));
        Assert.Equal([c, a, b], await GetIds($"{p}&sort=Title&isDescending=true"));
        // The ones without a value are always last
        Assert.Equal([b, a, c], await GetIds($"{p}&sort=Effort"));
        Assert.Equal([a, b, c], await GetIds($"{p}&sort=Effort&isDescending=true"));
        Assert.Equal(b, (await GetIds($"{p}&sort=Due&isDescending=true"))[0]);
        // Something that doesn't exist is ignored
        Assert.Equal(3, (await GetIds($"{p}&sort=nope&priority=nope&state=nope")).Length);
    }

    [Theory]
    [InlineData("Priority", "Now", "priority::text", "2", "0")]
    [InlineData("Effort", "XXL", "effort::text", "7", "0")]
    [InlineData("Due", "2031-02-03", "due_on::text", "2031-02-03", null)]
    [InlineData("Repeat", "2w", "repeat", "2w", null)]
    [InlineData("Repeat", "on", "repeat", "on0123456", null)]
    [InlineData("ToDo", "true", "is_to_do::text", "true", "false")]
    [InlineData("Waiting", "true", "is_waiting_on::text", "true", "false")]
    [InlineData("Reward", "true", "is_reward::text", "true", "false")]
    [InlineData("Done", "true", "(completed_on_utc is not null)::text", "true", "false")]
    [InlineData("Deleted", "true", "is_deleted::text", "true", "false")]
    public async Task Change_two_tasks_and_undo_it(string field, string value, string column, string expected, string? before)
    {
        var ids = new[] { await app.AddTask(NewName()), await app.AddTask(NewName()) };
        var other = await app.AddTask(NewName());

        var result = await Change(field, value, ids);
        Assert.StartsWith("2 tasks ", result.Message);
        foreach (var id in ids)
            Assert.Equal(expected, await GetTask<string>(id, column));
        Assert.Equal(before, await GetTask<string>(other, column));

        await Undo(result.UndoId);
        foreach (var id in ids)
            Assert.Equal(before, await GetTask<string>(id, column));
        // Only once
        Assert.Equal(HttpStatusCode.NotFound, (await Post("undo", new() { ["undoId"] = result.UndoId })).Status);
    }

    [Fact]
    public async Task Change_the_title_and_the_project()
    {
        var id = await app.AddTask(NewName());
        var projectId = await app.AddProject(NewName());
        _ = await Change("Title", " New\r\ntitle ", id);
        _ = await Change("Project", projectId, id);
        Assert.Equal($"New title|{projectId}", await GetTask<string>(id, "concat_ws('|', title, project_id)"));
        _ = await Change("Project", "", id);
        Assert.Equal("", await GetTask<string>(id, "project_id"));
    }

    [Theory]
    [InlineData("Title", " ")]
    [InlineData("Project", "nope")]
    [InlineData("Priority", "nope")]
    [InlineData("Priority", "99")]
    [InlineData("Effort", "")]
    [InlineData("Due", "2031-02-30")]
    [InlineData("Repeat", "0w")]
    [InlineData("Done", "maybe")]
    [InlineData("Deleted", "false")]
    [InlineData("nope", "true")]
    public async Task Values_that_are_not_possible(string field, string value)
    {
        var id = await app.AddTask("Same");
        var before = await GetTask<string>(id, "project_tasks::text");
        Assert.Equal(HttpStatusCode.BadRequest, (await Change(field, value, id)).Status);
        Assert.Equal(before, await GetTask<string>(id, "project_tasks::text"));
    }

    [Fact]
    public async Task Daily_tasks_are_skipped_for_a_due_date()
    {
        var (daily, other) = (await app.AddTask(NewName()), await app.AddTask(NewName()));
        _ = await Change("Repeat", "on135", daily);

        Assert.Equal("1 task changed. 1 task skipped: daily tasks have days instead of a due date.", (await Change("Due", "2031-02-03", daily, other)).Message);
        Assert.Null(await GetTask<string>(daily, "due_on::text"));
        // It keeps its days
        _ = await Change("Repeat", "on", daily, other);
        Assert.Equal("on135", await GetTask<string>(daily, "repeat"));
        Assert.Equal("on0123456", await GetTask<string>(other, "concat(repeat, due_on)"));
    }

    [Fact]
    public async Task Undo_brings_the_history_and_who_it_waits_on_back()
    {
        var id = await app.AddTask(NewName());
        _ = await app.Client.Post("/projects/tasks/save", new() { ["id"] = id, ["dueOn"] = "2031-01-31", ["repeatCount"] = "1", ["repeatUnit"] = "m", ["isWaitingOn"] = "true", ["waitingFor"] = "Sam" });
        const string ALL = "concat_ws('|', due_on, repeat, completed_on_utc, ready_on_utc, waiting_for, waiting_since_utc, (select string_agg(done_on_utc::text, ',') from task_completions where task_id = project_tasks.id))";
        var open = await GetTask<string>(id, ALL);

        var done = await Change("Done", "true", id);
        var rests = await GetTask<string>(id, ALL);
        Assert.StartsWith("2031-02-28|1m-31|", rests);
        await Undo((await Change("Done", "false", id)).UndoId);
        Assert.Equal(rests, await GetTask<string>(id, ALL));
        await Undo(done.UndoId);
        Assert.Equal(open, await GetTask<string>(id, ALL));

        await Undo((await Change("Waiting", "false", id)).UndoId);
        Assert.Equal(open, await GetTask<string>(id, ALL));
    }

    [Fact]
    public async Task Undo_leaves_later_changes_alone()
    {
        var id = await app.AddTask(NewName(), priority: "Soon");
        var result = await Change("Priority", "Urgent", id);
        _ = await Change("Title", "Later", id);
        await Undo(result.UndoId);
        Assert.Equal("Later|4", await GetTask<string>(id, "concat_ws('|', title, priority)"));
    }

    [Fact]
    public async Task The_line_in_the_note_changes_too()
    {
        var (noteId, id) = await app.AddLinkedLine(NewName("line"));
        var result = await Change("Done", "true", id);
        Assert.Contains("checked", await app.GetNote<string>(noteId, "body"));
        await Undo(result.UndoId);
        Assert.DoesNotContain("checked", await app.GetNote<string>(noteId, "body"));
    }

    [Fact]
    public async Task Not_the_ones_in_the_trash()
    {
        var id = await app.AddTask(NewName(), priority: "Soon");
        _ = await app.Client.Post("/projects/tasks/delete", new() { ["id"] = id });
        Assert.Equal("0 tasks changed.", (await Change("Priority", "Urgent", id)).Message);
        Assert.Equal(4, await GetTask<int>(id, "priority"));
    }
}
