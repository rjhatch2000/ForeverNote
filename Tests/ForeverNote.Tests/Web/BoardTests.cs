using ForeverNote.Tests.Infrastructure;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// The board. Has its own app, because the filter is remembered. The parts that need JavaScript are in Browser/BoardPageTests.
/// </summary>
public class BoardTests(OwnApp app) : IClassFixture<OwnApp>
{
    private const string FIELDS = "concat_ws('|', is_to_do::text, started_on_utc is not null, is_waiting_on::text, waiting_for, completed_on_utc is not null, due_on, ready_on_utc is not null)";

    private async Task<string> GetTask(string id) => (await app.Database.Get<string>($"select {FIELDS} from project_tasks where id = $1", id))!;

    private async Task<(HttpStatusCode Status, JsonElement Answer)> PostRaw(string action, Dictionary<string, string> values)
    {
        using var response = await app.Client.Post($"/tasks/board/{action}", new(values) { ["timeZone"] = "UTC" });
        return (response.StatusCode, response.StatusCode == HttpStatusCode.OK ? JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement : default);
    }

    private async Task<(HttpStatusCode Status, string? UndoId)> Post(string action, Dictionary<string, string> values)
    {
        var (status, answer) = await PostRaw(action, values);
        return (status, status == HttpStatusCode.OK ? answer.GetProperty("undoId").GetString() : null);
    }

    private Task<(HttpStatusCode Status, string? UndoId)> Move(string id, string stage) => Post("move", new() { ["id"] = id, ["stage"] = stage });

    [Fact]
    public async Task Move_and_undo()
    {
        var id = await app.AddTask(NewName());
        Assert.Equal("false|f|false|f|f", await GetTask(id));
        _ = await Move(id, "ToDo");
        Assert.Equal("true|f|false|f|f", await GetTask(id));
        _ = await Move(id, "Doing");
        Assert.Equal("true|t|false|f|f", await GetTask(id));
        _ = await Move(id, "Waiting");
        Assert.Equal("true|t|true|f|f", await GetTask(id));
        await app.Database.Execute("update project_tasks set waiting_for = 'Sam' where id = $1", id);

        var (_, undoId) = await Move(id, "Done");
        Assert.Equal("true|f|false|t|f", await GetTask(id));
        Assert.Equal(HttpStatusCode.OK, (await Post("undo", new() { ["undoId"] = undoId! })).Status);
        Assert.Equal("true|t|true|Sam|f|f", await GetTask(id));
        Assert.Equal(HttpStatusCode.NotFound, (await Post("undo", new() { ["undoId"] = undoId! })).Status);

        _ = await Move(id, "Later");
        Assert.Equal("false|f|false|f|f", await GetTask(id));
        Assert.Equal(HttpStatusCode.BadRequest, (await Move(id, "Nowhere")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await Move("nope", "Done")).Status);
    }

    [Fact]
    public async Task Add_to_a_column()
    {
        async Task<string> Add(string stage, string projectId = "", string tags = "")
        {
            var title = NewName();
            var (status, _) = await PostRaw("add", new() { ["titles"] = $"{title}\n", ["stage"] = stage, ["projectId"] = projectId, ["tags"] = tags });
            return status != HttpStatusCode.OK ? status.ToString() : (await app.Database.Get<string>(
                $"select concat_ws('|', {FIELDS}, waiting_since_utc is not null, project_id, array_to_string(tags, ',')) from project_tasks where title = $1", title))!;
        }
        Assert.Equal("false|f|false|f|f|f||", await Add("Later"));
        Assert.Equal("true|f|false|f|f|f||", await Add("ToDo"));
        Assert.Equal("true|t|false|f|f|f||", await Add("Doing"));
        Assert.Equal("false|f|true|f|f|t||", await Add("Waiting"));
        Assert.Equal("BadRequest", await Add("Done"));
        Assert.Equal("BadRequest", await Add("Nowhere"));
        Assert.Equal("NotFound", await Add("Later", "nope"));
        Assert.Equal(HttpStatusCode.BadRequest, (await PostRaw("add", new() { ["titles"] = " ", ["stage"] = "Later" })).Status);

        // The filter has to show it, by its project or by itself
        var projectId = await app.AddProject(NewName(), new() { ["tags"] = "add-home" });
        Assert.Equal($"false|f|false|f|f|f|{projectId}|", await Add("Later", projectId, "Add-Home, add-other"));
        Assert.Equal($"false|f|false|f|f|f|{projectId}|add-phone", await Add("Later", projectId, "add-phone"));
        Assert.Equal("false|f|false|f|f|f||add-home,add-other", await Add("Later", "", "ADD-HOME, add-other"));
    }

    [Fact]
    public async Task A_task_that_comes_back()
    {
        var id = await app.AddTask(NewName());
        _ = await app.Client.Post("/projects/tasks/save", new() { ["id"] = id, ["dueOn"] = "2099-01-01", ["repeatCount"] = "1", ["repeatUnit"] = "w", ["isDoing"] = "true" });
        Assert.Equal("false|t|false|f|2099-01-01|f", await GetTask(id));

        var (_, undoId) = await Move(id, "Done");
        Assert.Equal("false|f|false|t|2099-01-08|t", await GetTask(id));
        Assert.Equal(1L, await app.Database.Get<long>("select count(*) from task_completions where task_id = $1", id));
        _ = await Post("undo", new() { ["undoId"] = undoId! });
        Assert.Equal("false|t|false|f|2099-01-01|f", await GetTask(id));
        Assert.Equal(0L, await app.Database.Get<long>("select count(*) from task_completions where task_id = $1", id));
    }

    [Fact]
    public async Task Moving_changes_the_line_in_its_note()
    {
        var (noteId, taskId) = await app.AddLinkedLine(NewName("line"));
        _ = await Move(taskId, "Done");
        Assert.Contains("checked", await app.GetNote<string>(noteId, "body"));
        _ = await Move(taskId, "Doing");
        Assert.DoesNotContain("checked", await app.GetNote<string>(noteId, "body"));
    }

    [Fact]
    public async Task Remembers_the_filter()
    {
        var (one, two) = (NewName("one"), NewName("two"));
        var projectId = await app.AddProject(NewName(), new() { ["tags"] = "R&D, #home" });
        _ = await app.AddTask(one, projectId);
        _ = await app.AddTask(two);

        var url = $"/tasks/board?filter=true&project={projectId}&tag=R%26D";
        var page = await app.Client.GetPage(url);
        Assert.Contains(one, page);
        Assert.DoesNotContain(two, page);
        using (var response = await app.Client.Get("/tasks/board"))
            Assert.Equal(url, response.Headers.Location?.ToString());

        // Without a filter, that is remembered too
        Assert.Contains(two, await app.Client.GetPage("/tasks/board?filter=true"));
        Assert.Contains(two, await app.Client.GetPage("/tasks/board"));
    }

    [Fact]
    public async Task Tags()
    {
        var tag = NewName("Tag");
        _ = await app.AddNote(NewName(), tags: tag);
        // Written like the tag of the note
        var projectId = await app.AddProject(NewName(), new() { ["tags"] = $" #{tag.ToLowerInvariant()},, a  b , A B" });
        Assert.Equal($"{tag}|a b", await app.Database.Get<string>("select array_to_string(tags, '|') from projects where id = $1", projectId));
        var id = await app.AddTask(NewName());
        _ = await app.Client.Post("/projects/tasks/save", new() { ["id"] = id, ["tags"] = "<b>, A B" });
        Assert.Equal("<b>|a b", await app.Database.Get<string>("select array_to_string(tags, '|') from project_tasks where id = $1", id));
        Assert.Contains("&lt;b&gt;, a b", await app.Client.GetPage($"/projects/tasks/{id}"));
        Assert.Contains($"tag={Uri.EscapeDataString(tag)}", await app.Client.GetPage($"/projects/{projectId}"));
    }
}
