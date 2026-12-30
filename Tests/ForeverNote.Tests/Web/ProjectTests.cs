using ForeverNote.Tests.Infrastructure;
using System.Net;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// Has its own app, because it counts what is in the menu and empties the trash
/// </summary>
public class ProjectTests(OwnApp app) : IClassFixture<OwnApp>
{
    private static readonly string[] Titles = ["first", "second", "third"];

    private Task<T?> GetTask<T>(string id, string column) => app.Database.Get<T>($"select {column} from project_tasks where id = $1", id);

    // Without the menu
    private async Task<string> GetContent(string url) => (await app.Client.GetPage(url)).Split("class=\"app-content-header\"").Last();

    private async Task<int> GetMenuCount(string name) => int.Parse(Regex.Match(await app.Client.GetPage("/tags"), $@"{name} \((\d+)\)").Groups[1].Value);

    private async Task Save(string id, Dictionary<string, string> fields)
    {
        using var response = await app.Client.Post("/projects/tasks/save", new(fields) { ["id"] = id }, referrer: $"/projects/tasks/{id}");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private static void AssertOrder(string page, params string[] texts)
    {
        var places = texts.Select(x => page.IndexOf(x, StringComparison.Ordinal)).ToList();
        Assert.DoesNotContain(-1, places);
        Assert.Equal(places.Order(), places);
    }

    [Fact]
    public async Task Make_and_change_a_project()
    {
        var name = NewName();
        var notebook = NewName("Background");
        var notebookId = await app.AddNotebook(notebook);
        var id = await app.AddProject(name, new() { ["description"] = "Why & how", ["notebookId"] = notebookId, ["status"] = "OnHold", ["isReward"] = "true", ["priority"] = "Next" });

        var page = await GetContent($"/projects/{id}");
        Assert.Contains("Why &amp; how", page);
        // Its name is also in the form for a new note
        Assert.Contains($"/notebooks/notebook/{notebookId}\"><i", page);
        Assert.Contains($"</i>{notebook}</a>", page);
        Assert.Contains("On hold", page);
        Assert.Contains("fa-gift", page);
        Assert.Contains(name, await GetContent($"/notebooks/notebook/{notebookId}"));
        var form = await GetContent($"/projects/{id}/edit");
        Assert.Matches($"<option[^>]*selected[^>]*value=\"{notebookId}\"|<option[^>]*value=\"{notebookId}\"[^>]*selected", form);

        // Without a name it keeps the one it has. Boxes that aren't checked are not sent.
        _ = await app.Client.Post("/projects/save", new() { ["id"] = id, ["name"] = " ", ["status"] = "Active" });
        page = await GetContent($"/projects/{id}");
        Assert.Contains(name, page);
        Assert.DoesNotContain("On hold", page);
        Assert.DoesNotContain("fa-gift", page);
        Assert.DoesNotContain($"/notebooks/notebook/{notebookId}\"><i", page);

        using var response = await app.Client.Post("/projects/save", new() { ["name"] = " " });
        Assert.Equal("/projects/new", response.Headers.Location!.ToString());
        using var gone = await app.Client.Get("/projects/nope");
        Assert.Equal(HttpStatusCode.Redirect, gone.StatusCode);
    }

    [Fact]
    public async Task Project_of_a_deleted_notebook()
    {
        var notebookId = await app.AddNotebook(NewName());
        var id = await app.AddProject(NewName(), new() { ["notebookId"] = notebookId });
        _ = await app.Client.Post("/Notebooks/DeleteNotebook", new() { ["NotebookId"] = notebookId, ["Notes"] = "Trash" });

        Assert.DoesNotContain(notebookId, await GetContent($"/projects/{id}"));
        _ = await GetContent($"/projects/{id}/edit");
    }

    [Fact]
    public async Task Every_line_is_a_task_with_the_same_choices()
    {
        var name = NewName();
        var id = await app.AddProject(name);
        var titles = Titles.Select(NewName).ToList();

        using var response = await app.Client.Post("/projects/tasks/add", new()
        {
            ["titles"] = $"{titles[0]}\r\n\r\n  {titles[1]}  \n{titles[2]}\n", ["projectId"] = id, ["priority"] = "Soon", ["effort"] = "XL", ["isToDo"] = "true", ["isInProject"] = "true",
        }, referrer: $"/projects/{id}");

        Assert.StartsWith($"/projects/{id}", response.Headers.Location!.ToString());
        Assert.Equal(3L, await app.Database.Get<long>("select count(*) from project_tasks where project_id = $1 and priority = 4 and effort = 6 and is_to_do", id));
        AssertOrder(await GetContent($"/projects/{id}"), [.. titles]);
        AssertOrder(await GetContent("/tasks"), [name + "</a>", .. titles]);
    }

    [Fact]
    public async Task Important_tasks_come_first()
    {
        var id = await app.AddProject(NewName());
        var titles = new List<string>();
        foreach (var priority in new[] { "Deferred", "Backlog", "None", "Soon", "Next", "Now", "Urgent" })
        {
            titles.Insert(0, NewName(priority));
            _ = await app.AddTask(titles[0], id, priority);
        }
        // Of the same priority, the one with a date
        var dated = NewName("Dated");
        await app.SetTask(await app.AddTask(dated, id, "Now"), "setdue", "dueOn", "2031-02-03");
        titles.Insert(1, dated);

        AssertOrder(await GetContent($"/projects/{id}"), [.. titles]);
    }

    [Fact]
    public async Task Progress_and_what_is_next()
    {
        var name = NewName();
        var id = await app.AddProject(name);
        var first = NewName("a");
        var second = NewName("b");
        var firstId = await app.AddTask(first, id, "Urgent");
        var secondId = await app.AddTask(second, id);
        async Task<string> GetCard() => (await GetContent("/projects")).Split($"data-project-id=\"{id}\"")[1].Split("project-card")[0];

        var card = await GetCard();
        Assert.Contains("0 of 2 done", card);
        Assert.Contains(first, card);

        // What waits can't be next
        await Save(firstId, new() { ["projectId"] = id, ["priority"] = "Urgent", ["isWaitingOn"] = "true" });
        Assert.Contains(second, await GetCard());

        using var response = await app.Client.Post("/projects/tasks/setdone", new() { ["id"] = secondId, ["isDone"] = "true" });
        var json = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("\"progress\":\"1 of 2 done\"", json);
        Assert.Contains("\"percent\":50", json);
        card = await GetCard();
        Assert.Contains("1 of 2 done", card);
        Assert.Contains("Everything is waiting", card);

        _ = await app.Client.Post("/projects/save", new() { ["id"] = id, ["name"] = name, ["isOngoing"] = "true" });
        card = await GetCard();
        Assert.Contains("1 open, 1 done in the last 30 days", card);
        Assert.DoesNotContain("progress-bar", card);
        await app.Database.Execute("update project_tasks set completed_on_utc = now() - interval '31 days' where id = $1", secondId);
        Assert.Contains("1 open, 0 done in the last 30 days", await GetCard());
    }

    [Fact]
    public async Task Change_a_task()
    {
        var title = NewName();
        var id = await app.AddTask(title);
        var projectId = await app.AddProject(NewName());

        await Save(id, new()
        {
            ["title"] = title + "!", ["description"] = "More", ["projectId"] = projectId, ["effort"] = "XXS", ["priority"] = "Backlog",
            ["isToDo"] = "true", ["isWaitingOn"] = "true", ["isReward"] = "true", ["dueOn"] = "2031-02-03", ["isDone"] = "true",
        });
        Assert.Equal($"{title}!|More|{projectId}|1|5|true|true|true|2031-02-03|true", await GetTask<string>(id,
            "concat_ws('|', title, description, project_id, effort, priority, is_to_do::text, is_waiting_on::text, is_reward::text, due_on, (completed_on_utc is not null)::text)"));
        var form = await GetContent($"/projects/tasks/{id}");
        Assert.Contains("value=\"2031-02-03\"", form);
        Assert.Equal(4, Regex.Count(form, "(?<!task-day-[^>]*)checked=\"checked\""));

        await Save(id, new() { ["title"] = "", ["projectId"] = "nope" });
        Assert.Equal($"{title}!||0|0|false|false", await GetTask<string>(id, "concat_ws('|', title, project_id, effort, priority, is_to_do::text, (completed_on_utc is not null)::text)"));

        using var badDate = await app.Client.Post("/projects/tasks/setdue", new() { ["id"] = id, ["dueOn"] = "2031-02-30" });
        Assert.Equal(HttpStatusCode.BadRequest, badDate.StatusCode);
        using var gone = await app.Client.Post("/projects/tasks/setdone", new() { ["id"] = "nope", ["isDone"] = "true" });
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [Fact]
    public async Task Tasks_of_a_project_on_hold_are_only_on_its_own_page()
    {
        var name = NewName();
        var id = await app.AddProject(name);
        var title = NewName();
        await app.SetTask(await app.AddTask(title, id), "setdue", "dueOn", "2020-01-01");
        Assert.Contains(title, await GetContent("/tasks"));
        Assert.Contains(title, await GetContent("/"));
        var taskCount = await GetMenuCount("Tasks");
        var projectCount = await GetMenuCount("Projects");

        _ = await app.Client.Post("/projects/save", new() { ["id"] = id, ["name"] = name, ["status"] = "OnHold" });

        Assert.DoesNotContain(title, await GetContent("/tasks"));
        Assert.DoesNotContain(title, await GetContent("/"));
        Assert.Contains(title, await GetContent($"/projects/{id}"));
        Assert.Equal(taskCount - 1, await GetMenuCount("Tasks"));
        Assert.Equal(projectCount - 1, await GetMenuCount("Projects"));
    }

    private Task<string> AddInside(string parentId, string name, string status = "Active") => app.AddProject(name, new() { ["parentId"] = parentId, ["status"] = status });

    [Fact]
    public async Task Projects_inside_a_project()
    {
        var (house, room, wall) = (NewName("House"), NewName("Room"), NewName("Wall"));
        var houseId = await app.AddProject(house);
        var roomId = await AddInside(houseId, room);
        var wallId = await AddInside(roomId, wall);
        var title = NewName("Paint");
        var taskId = await app.AddTask(title, wallId);
        await app.SetTask(await app.AddTask(NewName(), roomId), "setdone", "isDone", "true");

        // How far it is counts everything inside it, but its page only lists its own tasks
        var page = await GetContent($"/projects/{houseId}");
        Assert.Contains("1 of 2 done", page);
        Assert.Contains($"data-project-id=\"{roomId}\"", page);
        Assert.DoesNotContain($"data-project-id=\"{wallId}\"", page);
        Assert.Contains($"/projects/{wallId}", page);
        Assert.DoesNotContain($"data-task-id=\"{taskId}\"", page);
        page = await GetContent($"/projects/{wallId}");
        AssertOrder(page, $"/projects/{houseId}\">{house}", $"/projects/{roomId}\">{room}", title);
        page = await GetContent("/projects");
        Assert.Contains($"data-project-id=\"{houseId}\"", page);
        Assert.DoesNotContain($"data-project-id=\"{roomId}\"", page);
        Assert.Contains($"{house} / {room} / {wall}", await GetContent("/tasks"));
        Assert.Contains(title, await GetContent($"/tasks/grid?project={houseId}"));
        AssertOrder(await app.Client.GetPage($"/print/project/{houseId}"), house, $"<h2>{room} ", $"<h2>{room} / {wall} ", title);

        // It can't go inside itself
        var form = await GetContent($"/projects/{roomId}/edit");
        Assert.Contains($"value=\"{houseId}\"", form.Split("project-parent\"")[2]);
        Assert.DoesNotContain($"value=\"{wallId}\"", form);
        _ = await app.Client.Post("/projects/save", new() { ["id"] = houseId, ["name"] = house, ["parentId"] = wallId });
        Assert.NotEqual(wallId, await app.Database.Get<string>("select parent_id from projects where id = $1", houseId));
        _ = await app.Client.Post("/projects/save", new() { ["id"] = wallId, ["name"] = wall, ["parentId"] = "" });
        Assert.Equal("", await app.Database.Get<string>("select parent_id from projects where id = $1", wallId));
    }

    [Fact]
    public async Task The_menu_has_the_active_projects()
    {
        var id = await app.AddProject(NewName());
        var name = NewName("Inside");
        var insideId = await AddInside(id, name);
        var pausedId = await AddInside(id, NewName(), "OnHold");
        _ = await app.AddTask(NewName(), insideId);
        _ = await app.AddTask(NewName(), id);
        async Task<string> GetItem(string projectId, string url = "/tags") => Regex.Match(await app.Client.GetPage(url), $"<li[^>]*data-menu-item=\"project-{projectId}\"[^>]*>.*?</a>", RegexOptions.Singleline).Value;

        Assert.Contains("(2)", await GetItem(id));
        Assert.Contains($"{name} (1)", await GetItem(insideId));
        Assert.Equal("", await GetItem(pausedId));
        Assert.Contains("nav-link active", await GetItem(insideId, $"/projects/{insideId}"));
        Assert.Contains($"\"{insideId}\":1", await app.Client.GetPage("/projects/opencounts"));

        foreach (var isExpanded in new[] { true, false })
        {
            using var response = await app.Client.Post("/projects/setexpanded", new() { ["id"] = id, ["isExpanded"] = isExpanded ? "true" : "false" });
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal(isExpanded, (await GetItem(id)).Contains("menu-open"));
        }
        using var missing = await app.Client.Post("/projects/setexpanded", new() { ["id"] = "nope", ["isExpanded"] = "true" });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task The_trash_has_a_heading_for_each_kind()
    {
        var (project, task, note) = (NewName("P"), NewName("T"), NewName("N"));
        _ = await app.Client.Post("/projects/delete", new() { ["id"] = await app.AddProject(project) });
        _ = await app.Client.Post("/projects/tasks/delete", new() { ["id"] = await app.AddTask(task) });
        _ = await app.TrashNote(await app.AddNote(note));
        AssertOrder(await GetContent("/trash"), "</i>Projects <", project, "</i>Tasks <", task, "</i>Notes <", note);
    }

    [Fact]
    public async Task What_is_inside_a_project_on_hold_is_on_hold_too()
    {
        var name = NewName();
        var id = await app.AddProject(name);
        var insideId = await AddInside(id, NewName());
        var title = NewName();
        _ = await app.AddTask(title, insideId);
        Assert.Contains(title, await GetContent("/tasks"));
        var (taskCount, projectCount) = (await GetMenuCount("Tasks"), await GetMenuCount("Projects"));

        _ = await app.Client.Post("/projects/save", new() { ["id"] = id, ["name"] = name, ["status"] = "OnHold" });
        Assert.DoesNotContain(title, await GetContent("/tasks"));
        Assert.Contains($"On hold, like {name}", await GetContent($"/projects/{insideId}"));
        var pausedId = await AddInside(insideId, NewName(), "OnHold");
        Assert.Contains("On hold</small>", (await GetContent($"/projects/{insideId}")).Split($"data-project-id=\"{pausedId}\"")[1]);
        Assert.Equal((taskCount - 1, projectCount - 2), (await GetMenuCount("Tasks"), await GetMenuCount("Projects")));
    }

    [Fact]
    public async Task Trash_with_projects_inside()
    {
        var id = await app.AddProject(NewName());
        var insideId = await AddInside(id, NewName("Inside"));
        var goneName = NewName("Gone before");
        var goneId = await AddInside(id, goneName);
        var title = NewName();
        var taskId = await app.AddTask(title, insideId);
        Task<string?> GetName(string projectId) => app.Database.Get<string>("select name from projects where id = $1", projectId);

        using (var response = await app.Client.Post("/projects/delete", new() { ["id"] = goneId }))
            Assert.Equal($"/projects/{id}", response.Headers.Location!.ToString());
        _ = await app.Client.Post("/projects/delete", new() { ["id"] = id });
        Assert.DoesNotContain(title, await GetContent("/tasks"));
        using (var response = await app.Client.Get($"/projects/{insideId}"))
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        // Only what was deleted by itself is listed
        var trash = await GetContent("/trash");
        Assert.Contains(goneName, trash);
        Assert.DoesNotContain(insideId, trash);

        _ = await app.Client.Post("/trash/RestoreProject", new() { ["id"] = id });
        Assert.Contains(title, await GetContent($"/projects/{insideId}"));
        Assert.DoesNotContain(goneName, await GetContent($"/projects/{id}"));

        _ = await app.Client.Post("/projects/delete", new() { ["id"] = id });
        _ = await app.Client.Post("/trash/DeleteProjectForever", new() { ["id"] = id });
        Assert.Null(await GetName(insideId));
        Assert.Null(await GetTask<string>(taskId, "id"));
        Assert.NotNull(await GetName(goneId));
        // What it was part of is gone
        _ = await app.Client.Post("/trash/RestoreProject", new() { ["id"] = goneId });
        Assert.Contains(goneName, await GetContent("/projects"));
    }

    [Fact]
    public async Task Home_has_only_the_tasks_that_are_due()
    {
        var late = NewName();
        var later = NewName();
        await app.SetTask(await app.AddTask(late), "setdue", "dueOn", "2020-01-01");
        await app.SetTask(await app.AddTask(later), "setdue", "dueOn", "2090-01-01");

        var page = await GetContent("/");
        Assert.Contains(late, page);
        Assert.DoesNotContain(later, page);
        AssertOrder(await GetContent("/tasks"), late, later);
    }

    [Fact]
    public async Task Search()
    {
        var word = NewName("w").Replace(" ", "");
        var projectId = await app.AddProject(NewName(), new() { ["description"] = $"about {word}" });
        var id = await app.AddTask($"Paint {word}", projectId);
        await app.SetTask(id, "setdone", "isDone", "true");

        var page = await GetContent($"/search?q={word}");
        Assert.Contains("0 notes, 1 project and 1 task found", page);
        Assert.Contains($"/projects/{projectId}", page);
        Assert.Contains($"/projects/tasks/{id}", page);

        page = await GetContent($"/search?q=PAINT+{word}");
        Assert.Contains("0 notes and 1 task found", page);
    }

    [Fact]
    public async Task Trash()
    {
        var name = NewName("project");
        var title = NewName("in it");
        var goneTitle = NewName("deleted before");
        var projectId = await app.AddProject(name);
        var id = await app.AddTask(title, projectId);
        var goneId = await app.AddTask(goneTitle, projectId);
        var trashCount = await GetMenuCount("Trash");

        _ = await app.Client.Post("/projects/tasks/delete", new() { ["id"] = goneId });
        Assert.DoesNotContain(goneTitle, await GetContent($"/projects/{projectId}"));
        _ = await app.Client.Post("/projects/delete", new() { ["id"] = projectId });

        Assert.Equal(trashCount + 2, await GetMenuCount("Trash"));
        var trash = await GetContent("/trash");
        Assert.Contains(name, trash);
        Assert.Contains(goneTitle, trash);
        Assert.DoesNotContain(title, trash);
        Assert.DoesNotContain(title, await GetContent("/tasks"));
        Assert.Contains("0 notes found", await GetContent($"/search?q={Uri.EscapeDataString($"\"{title}\"")}"));
        using (var response = await app.Client.Get($"/projects/tasks/{id}"))
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        // Its tasks come back with it, but not the one that was deleted by itself
        _ = await app.Client.Post("/trash/RestoreProject", new() { ["id"] = projectId });
        var page = await GetContent($"/projects/{projectId}");
        Assert.Contains(title, page);
        Assert.DoesNotContain(goneTitle, page);

        // Without its project, a task would be out of sight
        _ = await app.Client.Post("/projects/delete", new() { ["id"] = projectId });
        _ = await app.Client.Post("/trash/RestoreTask", new() { ["id"] = goneId });
        Assert.Equal("", await GetTask<string>(goneId, "project_id"));
        Assert.Contains(goneTitle, await GetContent("/tasks"));

        // Only what is in the trash
        _ = await app.Client.Post("/trash/DeleteTaskForever", new() { ["id"] = goneId });
        Assert.NotNull(await GetTask<string>(goneId, "id"));
        _ = await app.Client.Post("/trash/DeleteProjectForever", new() { ["id"] = projectId });
        Assert.Null(await GetTask<string>(id, "id"));
        Assert.Null(await app.Database.Get<string>("select id from projects where id = $1", projectId));

        var kept = await app.AddProject(NewName());
        var keptTask = await app.AddTask(NewName(), kept);
        _ = await app.Client.Post("/trash/DeleteProjectForever", new() { ["id"] = kept });
        _ = await app.Client.Post("/projects/tasks/delete", new() { ["id"] = goneId });
        _ = await app.Client.Post("/trash/Empty", []);
        Assert.Null(await GetTask<string>(goneId, "id"));
        Assert.NotNull(await GetTask<string>(keptTask, "id"));
        Assert.Equal(0, await GetMenuCount("Trash"));
    }
}
