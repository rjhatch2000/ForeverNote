using ForeverNote.Tests.Infrastructure;
using System.Net;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// What a role limits. Everyone here has roles of their own, so the tests don't change the limits of each other.
/// </summary>
public class LimitTests(OwnApp app) : IClassFixture<OwnApp>
{
    private const int MEGABYTE = 1024 * 1024;

    private sealed record Person(Client Client, string Email, string Id);

    private async Task<HttpStatusCode> SaveRole(Client client, string id, string name, Dictionary<string, string> limits, params (string, string)[] extra)
    {
        using var response = await client.Post("/settings/roles/save", new(limits.ToDictionary(x => $"max{x.Key}", x => x.Value)) { ["id"] = id, ["name"] = name }, extra: extra);
        return response.StatusCode;
    }

    private async Task<string> AddRole(Dictionary<string, string> limits, params (string, string)[] extra)
    {
        var name = NewName("role");
        Assert.Equal(HttpStatusCode.Redirect, await SaveRole(app.Client, "", name, limits, extra));
        return (await app.Database.Get<string>("select id from roles where name = $1", name))!;
    }

    private async Task SetRoles(string id, params string[] roleIds)
    {
        using var response = await app.Client.Post("/settings/accounts/roles", new() { ["id"] = id }, extra: [.. roleIds.Select(x => ("roleIds", x))]);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private async Task<Person> Add(params string[] roleIds)
    {
        var email = $"{NewName("p").Replace(" ", "")}@example.com";
        var client = await app.AddUser(email);
        var id = (await app.Database.Get<string>("select id from users where email = $1", email))!;
        await SetRoles(id, roleIds);
        return new(client, email, id);
    }

    private static async Task<HttpStatusCode> Post(Person person, string url, Dictionary<string, string> fields)
    {
        using var response = await person.Client.Post(url, fields);
        return response.StatusCode;
    }

    private static Task<HttpStatusCode> AddNote(Person person, string title, string body = "") =>
        Post(person, "/Notes/CreateNoteFromModal", new() { ["Title"] = title, ["Body"] = body, ["SelectedNotebookId"] = "", ["Tags"] = "" });

    private static Task<HttpStatusCode> SaveNote(Person person, string id, string title, string body, string isPinned = "false") => Post(person, "/Notes/Save", new()
    {
        ["Note.Id"] = id, ["Note.Title"] = title, ["Note.Body"] = body, ["Note.BodyIsHtml"] = "true", ["Note.NotebookId"] = "", ["Note.ShowOnHomePage"] = isPinned,
    });

    private static Task<HttpStatusCode> Trash(Person person, string id) => Post(person, "/Notes/Delete", new() { ["Note.Id"] = id });

    private static Task<HttpStatusCode> Restore(Person person, string id) => Post(person, "/trash/Restore", new() { ["noteId"] = id });

    private async Task<string> GetId(string table, string column, string value) => (await app.Database.Get<string>($"select id from {table} where {column} = $1", value))!;

    private Task<long> Count(string table, Person person) => app.Database.Get<long>($"select count(*) from {table} where user_id = $1", person.Id);

    [Fact]
    public async Task Nothing_is_added_at_the_limit_but_the_rest_still_works()
    {
        var person = await Add(await AddRole(new() { ["Notes"] = "2", ["Notebooks"] = "1", ["Tasks"] = "2", ["Projects"] = "1" }));
        var titles = new[] { NewName(), NewName(), NewName() };
        Assert.Equal(HttpStatusCode.Redirect, await AddNote(person, titles[0]));
        Assert.Equal(HttpStatusCode.Redirect, await AddNote(person, titles[1]));
        Assert.Equal(HttpStatusCode.Forbidden, await AddNote(person, titles[2]));
        Assert.Equal(2, await Count("notes", person));

        // The Inbox that the notes are in doesn't count
        var notebook = NewName();
        Dictionary<string, string> Notebook(string name) => new() { ["Title"] = name, ["Description"] = "", ["SelectedParentNotebookId"] = "" };
        Assert.Equal(HttpStatusCode.Redirect, await Post(person, "/Notebooks/CreateNotebook", Notebook(notebook)));
        Assert.Equal(HttpStatusCode.Forbidden, await Post(person, "/Notebooks/CreateNotebook", Notebook(NewName())));

        Assert.Equal(HttpStatusCode.Redirect, await Post(person, "/projects/save", new() { ["name"] = NewName() }));
        Assert.Equal(HttpStatusCode.Forbidden, await Post(person, "/projects/save", new() { ["name"] = NewName() }));

        // All lines or none
        var task = NewName("task");
        Assert.Equal(HttpStatusCode.Redirect, await Post(person, "/projects/tasks/add", new() { ["titles"] = task }));
        Assert.Equal(HttpStatusCode.Forbidden, await Post(person, "/projects/tasks/add", new() { ["titles"] = "a\nb" }));
        Assert.Equal(1, await Count("project_tasks", person));

        // Changing, finishing and deleting
        var id = await GetId("notes", "title", titles[0]);
        Assert.Equal(HttpStatusCode.Redirect, await SaveNote(person, id, titles[0], "<p>changed</p>"));
        Assert.Equal("<p>changed</p>", await app.GetNote<string>(id, "body"));
        Assert.Equal(HttpStatusCode.OK, await Post(person, "/projects/tasks/setdone", new() { ["id"] = await GetId("project_tasks", "title", task), ["isDone"] = "true" }));
        Assert.Equal(HttpStatusCode.Redirect, await Trash(person, id));
        Assert.Equal(HttpStatusCode.Redirect, await AddNote(person, titles[2]));

        var settings = await person.Client.GetPage("/settings");
        Assert.Matches("data-limit=\"Notes\"[\\s\\S]*?2 of 2[\\s\\S]*?Full", settings);
        Assert.Matches("data-limit=\"Notebooks\"[\\s\\S]*?1 of 1", settings);

        // Someone without a limit isn't in the way
        var other = await Add();
        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.Redirect, await AddNote(other, NewName()));
    }

    [Fact]
    public async Task Restoring_can_go_over_a_limit_once()
    {
        var person = await Add(await AddRole(new() { ["Notes"] = "1" }));
        var ids = new List<string>();
        for (var i = 0; i < 3; i++)
        {
            var title = NewName();
            Assert.Equal(HttpStatusCode.Redirect, await AddNote(person, title));
            ids.Add(await GetId("notes", "title", title));
            if (i < 2)
                Assert.Equal(HttpStatusCode.Redirect, await Trash(person, ids[i]));
        }
        Assert.Equal(HttpStatusCode.Redirect, await Restore(person, ids[0]));
        Assert.Equal(HttpStatusCode.Forbidden, await Restore(person, ids[1]));
        Assert.True(await app.GetNote<bool>(ids[1], "is_deleted"));
        Assert.Matches("data-limit=\"Notes\"[\\s\\S]*?2 of 1[\\s\\S]*?Over the limit", await person.Client.GetPage("/settings"));

        // Only when there is less again. The page of the trash still has it.
        Assert.Contains(ids[1], await person.Client.GetPage("/trash"));
        Assert.Equal(HttpStatusCode.Redirect, await Trash(person, ids[0]));
        Assert.Equal(HttpStatusCode.Redirect, await Restore(person, ids[1]));
    }

    [Fact]
    public async Task A_project_counts_with_what_is_in_it()
    {
        var person = await Add(await AddRole(new() { ["Tasks"] = "2" }));
        var (project, title) = (NewName(), NewName());
        Assert.Equal(HttpStatusCode.Redirect, await Post(person, "/projects/save", new() { ["name"] = project }));
        var projectId = await GetId("projects", "name", project);
        Assert.Equal(HttpStatusCode.Redirect, await Post(person, "/projects/tasks/add", new() { ["titles"] = "a\nb", ["projectId"] = projectId }));
        Assert.Equal(HttpStatusCode.Redirect, await Post(person, "/projects/delete", new() { ["id"] = projectId }));
        Assert.Equal(HttpStatusCode.Redirect, await Post(person, "/projects/tasks/add", new() { ["titles"] = $"{title}\nd" }));

        // From 2 to 4 at once, and then nothing more
        Assert.Equal(HttpStatusCode.Redirect, await Post(person, "/trash/RestoreProject", new() { ["id"] = projectId }));
        var taskId = await GetId("project_tasks", "title", title);
        Assert.Equal(HttpStatusCode.Redirect, await Post(person, "/projects/tasks/delete", new() { ["id"] = taskId }));
        Assert.Equal(HttpStatusCode.Forbidden, await Post(person, "/trash/RestoreTask", new() { ["id"] = taskId }));
    }

    [Fact]
    public async Task Megabytes_can_go_over_once_and_then_texts_and_files_are_read_only()
    {
        var person = await Add(await AddRole(new() { ["Megabytes"] = "1" }));
        var (small, large) = (NewName(), NewName());
        Assert.Equal(HttpStatusCode.Redirect, await AddNote(person, small, "small"));
        Assert.Equal(HttpStatusCode.Redirect, await AddNote(person, large));
        var (smallId, largeId) = (await GetId("notes", "title", small), await GetId("notes", "title", large));
        Assert.DoesNotContain("size-warning", await person.Client.GetPage("/notes"));
        var task = NewName();
        Assert.Equal(HttpStatusCode.Redirect, await Post(person, "/projects/tasks/add", new() { ["titles"] = task }));
        var taskId = await GetId("project_tasks", "title", task);

        // Over the limit in one time
        Assert.Equal(HttpStatusCode.Redirect, await SaveNote(person, smallId, small, "<ul class=\"checklist\"><li>one</li></ul>"));
        var text = new string('x', MEGABYTE + 1000);
        Assert.Equal(HttpStatusCode.Redirect, await SaveNote(person, largeId, large, $"<p>{text}</p>"));
        Assert.Contains("size-warning", await person.Client.GetPage("/notes"));

        // Nothing new, also no longer or a bit shorter text
        Assert.Equal(HttpStatusCode.Forbidden, await AddNote(person, NewName()));
        Assert.Equal(HttpStatusCode.Forbidden, await Post(person, "/projects/tasks/add", new() { ["titles"] = "a" }));
        Assert.Equal(HttpStatusCode.Forbidden, await SaveNote(person, smallId, small, "<p>other</p>"));
        Assert.Equal(HttpStatusCode.Forbidden, await SaveNote(person, largeId, large, $"<p>{text[..^10]}</p>"));
        using (var file = await person.Client.PostFile($"/notes/files/{smallId}", "file", [1, 2, 3], "a.txt"))
        {
            Assert.Equal(HttpStatusCode.Forbidden, file.StatusCode);
            Assert.Contains("your limit of 1 MB", await file.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        }
        Assert.Equal(0, await Count("note_files", person));

        // Pinning and finishing
        Assert.Equal(HttpStatusCode.Redirect, await SaveNote(person, largeId, large, $"<p>{text}</p>", isPinned: "true"));
        Assert.True(await app.GetNote<bool>(largeId, "show_on_home_page"));
        Assert.Equal(HttpStatusCode.OK, await Post(person, "/projects/tasks/setdone", new() { ["id"] = taskId, ["isDone"] = "true" }));
        Assert.Equal(HttpStatusCode.Redirect, await SaveNote(person, smallId, small, "<ul class=\"checklist\"><li class=\"checked\">one</li></ul>"));

        // An edit that brings it under the limit
        Assert.Equal(HttpStatusCode.Redirect, await SaveNote(person, largeId, large, $"<p>{text[..^5000]}</p>"));
        Assert.DoesNotContain("size-warning", await person.Client.GetPage("/notes"));
        Assert.Equal(HttpStatusCode.Redirect, await SaveNote(person, smallId, small, "<p>other</p>"));

        // Files count too, and so do restored notes
        using (var file = await person.Client.PostFile($"/notes/files/{smallId}", "file", new byte[MEGABYTE], "a.bin"))
            Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, await Trash(person, largeId));
        Assert.Contains("size-warning", await person.Client.GetPage("/notes"));
        Assert.Equal(HttpStatusCode.Forbidden, await Restore(person, largeId));
        Assert.Equal(HttpStatusCode.Redirect, await Trash(person, smallId));
        Assert.Equal(HttpStatusCode.Redirect, await Restore(person, largeId));
    }

    [Fact]
    public async Task Images_and_recordings_count_too()
    {
        var person = await Add(await AddRole(new() { ["Megabytes"] = "1" }));
        var title = NewName();
        Assert.Equal(HttpStatusCode.Redirect, await AddNote(person, title));
        var id = await GetId("notes", "title", title);
        var image = CreateImage(30, 20);
        using (var response = await person.Client.PostFile($"/notes/images/{id}", "file", image, "a.png"))
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(image.Length, await app.Database.Get<long>("select size from pictures where object_id = $1", id));
        using (var response = await person.Client.PostFile($"/notes/recordings/{id}", "file", CreateRecording(MEGABYTE), "r", new() { ["title"] = "r", ["duration"] = "5" }))
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using (var response = await person.Client.PostFile($"/notes/images/{id}", "file", image, "b.png"))
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(1, await Count("pictures", person));
    }

    [Fact]
    public async Task An_import_over_the_limit_adds_nothing()
    {
        var person = await Add();
        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.Redirect, await AddNote(person, NewName()));
        using var export = await person.Client.Get("/Notes/Export");
        var zip = await export.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);

        var other = await Add(await AddRole(new() { ["Notes"] = "2" }));
        using var import = await other.Client.PostFile("/Notes/Import", "file", zip, "export.zip");
        Assert.Equal(HttpStatusCode.Forbidden, import.StatusCode);
        Assert.Equal(0, await Count("notes", other));
        Assert.Equal(0, await Count("notebooks", other));
    }

    [Fact]
    public async Task Two_at_once_do_not_both_get_the_last_place()
    {
        var person = await Add(await AddRole(new() { ["Notes"] = "3" }));
        // The Inbox first
        Assert.Equal(HttpStatusCode.Redirect, await AddNote(person, NewName()));
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => AddNote(person, NewName())));
        Assert.Equal(2, results.Count(x => x == HttpStatusCode.Redirect));
        Assert.Equal(3, await Count("notes", person));
    }

    [Fact]
    public async Task The_highest_limit_counts()
    {
        var (one, two, silent) = (await AddRole(new() { ["Notes"] = "1" }), await AddRole(new() { ["Notes"] = "2" }), await AddRole([]));
        var unlimited = await AddRole([], ("noLimit", "Notes"));
        var person = await Add(one, two, silent);
        Assert.Equal(HttpStatusCode.Redirect, await AddNote(person, NewName()));
        Assert.Equal(HttpStatusCode.Redirect, await AddNote(person, NewName()));
        Assert.Equal(HttpStatusCode.Forbidden, await AddNote(person, NewName()));
        await SetRoles(person.Id, one, unlimited);
        Assert.Equal(HttpStatusCode.Redirect, await AddNote(person, NewName()));
        await SetRoles(person.Id, one);
        Assert.Equal(HttpStatusCode.Forbidden, await AddNote(person, NewName()));
        await SetRoles(person.Id, one, "administrator");
        Assert.Equal(HttpStatusCode.Redirect, await AddNote(person, NewName()));
    }

    [Fact]
    public async Task Only_an_administrator_changes_limits()
    {
        foreach (var wrong in new[] { "-1", "-5", "1.5", "many", "99999999999" })
            Assert.Equal(HttpStatusCode.OK, await SaveRole(app.Client, "", NewName("wrong"), new() { ["Notes"] = wrong }));

        var limited = await AddRole(new() { ["Notes"] = "5", ["Megabytes"] = "10" });
        var name = (await app.Database.Get<string>("select name from roles where id = $1", limited))!;
        Assert.Contains("at most 5 notes, at most 10 megabytes", await app.Client.GetPage("/settings/roles"));
        Assert.Contains("at most 5 notes", await app.Client.GetPage("/settings/log"));

        var manager = await Add(await AddRole([], ("permissions", "ManageRoles")));
        Assert.Matches("id=\"role-limits\"[^>]*disabled", await manager.Client.GetPage($"/settings/roles/{limited}"));
        Assert.Equal(HttpStatusCode.Redirect, await SaveRole(manager.Client, limited, name, new() { ["Notes"] = "500" }, ("noLimit", "Megabytes")));
        Assert.Equal("5 10", await app.Database.Get<string>("select concat_ws(' ', max_notes, max_megabytes) from roles where id = $1", limited));
        // Who has it would lose the limit
        Assert.Equal(HttpStatusCode.NotFound, await Post(manager, "/settings/roles/delete", new() { ["id"] = limited }));
        Assert.Equal(HttpStatusCode.Redirect, await SaveRole(app.Client, limited, name, []));
        Assert.Equal(HttpStatusCode.Redirect, await Post(manager, "/settings/roles/delete", new() { ["id"] = limited }));
    }
}
