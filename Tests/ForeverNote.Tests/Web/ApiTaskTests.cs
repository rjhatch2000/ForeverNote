using ForeverNote.Tests.Infrastructure;
using System.Net;
using System.Text.Json;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// Adding tasks with a key, like the browser plugin does
/// </summary>
public class ApiTaskTests(App app)
{
    private async Task<(HttpStatusCode Status, JsonElement Answer)> Create(object body, string? key = null)
    {
        using var response = await Client.Api(app.Address, HttpMethod.Post, "/api/Task/CreateTask", key ?? await app.AddKey(NewName("Tasks")), body);
        var text = await response.Content.ReadAsStringAsync();
        return (response.StatusCode, response.IsSuccessStatusCode ? JsonDocument.Parse(text).RootElement : default);
    }

    private Task<string?> GetTask(string id, string columns) => app.Database.Get<string>($"select concat_ws('|', {columns}) from project_tasks where id = $1", id);

    [Fact]
    public async Task Add_a_task()
    {
        var projectId = await app.AddProject(NewName());
        var noteId = await app.AddNote(NewName());

        var (status, answer) = await Create(new
        {
            title = " Read\nthis ", description = " https://example.org/ ", projectId, priority = "Next", effort = "XS", dueOn = "2031-02-03", isToDo = true, noteId,
        });

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal($"Read this|https://example.org/|{projectId}|3|2|2031-02-03|true|{noteId}",
            await GetTask(answer.GetProperty("id").GetString()!, "title, description, project_id, priority, effort, due_on, is_to_do::text, array_to_string(note_ids, ',')"));
    }

    [Fact]
    public async Task Only_a_title_or_a_project_that_is_gone()
    {
        foreach (var body in new object[] { new { title = "Only this" }, new { title = "Only this", projectId = "nope", priority = "", dueOn = "", noteId = "" } })
        {
            var (_, answer) = await Create(body);
            Assert.Equal("Only this|||0|0|false|0", await GetTask(answer.GetProperty("id").GetString()!, "title, description, project_id, priority, effort, due_on, is_to_do::text, cardinality(note_ids)"));
        }
    }

    [Fact]
    public async Task What_is_not_possible()
    {
        var title = NewName();
        var trashed = await app.AddNote(NewName());
        _ = await app.TrashNote(trashed);
        foreach (var body in new object[]
        {
            new { title = " " }, new { title, priority = "2" }, new { title, effort = "huge" }, new { title, dueOn = "tomorrow" },
            new { title, noteId = "nope" }, new { title, noteId = trashed },
        })
            Assert.Equal(HttpStatusCode.BadRequest, (await Create(body)).Status);
        Assert.Equal(0L, await app.Database.Get<long>("select count(*) from project_tasks where title = $1", title));
    }

    [Fact]
    public async Task The_choices()
    {
        var (active, hold, finished) = (NewName("active"), NewName("hold"), NewName("finished"));
        _ = await app.AddProject(active, new() { ["description"] = "the secret text" });
        _ = await app.AddProject(hold, new() { ["status"] = "OnHold" });
        _ = await app.AddProject(finished, new() { ["status"] = "Finished" });

        using var response = await Client.Api(app.Address, HttpMethod.Get, "/api/Task/GetChoices", await app.AddKey(NewName("Tasks")));
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.DoesNotContain("secret", text);
        Assert.DoesNotContain(finished, text);
        var choices = JsonDocument.Parse(text).RootElement;
        var projects = choices.GetProperty("projects").EnumerateArray().ToDictionary(x => x.GetProperty("name").GetString()!, x => x.GetProperty("isOnHold").GetBoolean());
        Assert.False(projects[active]);
        Assert.True(projects[hold]);
        Assert.Equal("Urgent", choices.GetProperty("priorities")[0].GetString());
        Assert.Equal(("XXS", 5), (choices.GetProperty("efforts")[0].GetProperty("name").GetString(), choices.GetProperty("efforts")[0].GetProperty("minutes").GetInt32()));
    }

    [Fact]
    public async Task Another_website_can_not_use_the_login_of_the_browser()
    {
        var title = NewName();
        using var response = await app.Client.Http.PostAsync("/api/Task/CreateTask",
            new StringContent($"{{\"title\":\"{title}\"}}", System.Text.Encoding.UTF8, "application/json"), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0L, await app.Database.Get<long>("select count(*) from project_tasks where title = $1", title));
    }

    [Fact]
    public async Task Links_in_the_description_can_be_clicked()
    {
        var id = await app.AddTask(NewName());
        _ = await app.Client.Post("/projects/tasks/save", new()
        {
            ["id"] = id, ["description"] = "See https://example.org/a?b=1&c=2, (http://example.org/x) and https://example.org/Bridge_(game). Not javascript:alert(1) or \"https://\"."
        });
        var html = await app.Client.GetPage($"/projects/tasks/{id}");
        var links = System.Text.RegularExpressions.Regex.Matches(html, "task-link[^>]*><a href=\"([^\"]*)\"").Select(x => WebUtility.HtmlDecode(x.Groups[1].Value));
        Assert.Equal(["https://example.org/a?b=1&c=2", "http://example.org/x", "https://example.org/Bridge_(game)"], links);
    }
}
