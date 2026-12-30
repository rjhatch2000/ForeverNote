using ForeverNote.Tests.Infrastructure;
using System.Net;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// More than one user. Has its own app, because other tests expect one account.
/// </summary>
public class AccountTests(OwnApp app) : IClassFixture<OwnApp>
{
    private const string PASSWORD = "password-of-another";

    private static string NewEmail() => $"{NewName("u").Replace(" ", "")}@example.com";

    /// <summary>One of everything, of the administrator</summary>
    private async Task<Dictionary<string, string>> AddAll(string word)
    {
        var notebook = await app.AddNotebook($"notebook {word}");
        _ = await app.Client.PostFile("/Notebooks/EditNotebook", "Picture", CreateImage(40, 40), "n.png", new() { ["NotebookId"] = notebook, ["Name"] = $"notebook {word}" });
        var note = await app.AddNote($"note {word}", $"text {word}", notebook, $"tag-{word}");
        _ = await app.Client.Post("/Notes/SetPinned", new() { ["noteId"] = note, ["isPinned"] = "true" });
        _ = await app.Client.PostFile($"/notes/images/{note}", "file", CreateImage(30, 20), "a.png");
        var project = await app.AddProject($"project {word}", new() { ["notebookId"] = notebook });
        var task = await app.AddTask($"task {word}", project);
        _ = await app.Client.Post("/hat/save", new() { ["name"] = $"hat {word}" });
        var trashed = await app.AddNote($"trashed {word}", notebookId: notebook);
        _ = await app.TrashNote(trashed);
        return new()
        {
            ["notebook"] = notebook, ["note"] = note, ["project"] = project, ["task"] = task, ["trashed"] = trashed,
            ["hat"] = (await app.Database.Get<string>("select id from hats where name = $1", $"hat {word}"))!,
            ["picture"] = (await app.GetNotebook<string>(notebook, "picture_id"))!,
            ["image"] = (await app.Database.Get<string>("select id from pictures where object_id = $1", note))!,
            ["file"] = await app.AddFile(note, $"{word}.txt", [1, 2, 3]),
            ["recording"] = await app.AddRecording(note, $"recording {word}"),
            ["alert"] = await app.AddAlert(note, DateTime.UtcNow.AddDays(1), $"alert {word}"),
        };
    }

    // Everything that a request could change
    private async Task<string> GetRows()
    {
        var rows = new List<string?>();
        foreach (var table in new[] { "notebooks", "notes", "projects", "project_tasks", "hats", "pictures", "note_files", "note_recordings", "note_alerts" })
            rows.Add(await app.Database.Get<string>($"select string_agg(x::text, e'\\n' order by x.id) from {table} x where user_id = (select id from users where is_admin)"));
        return string.Join("\n\n", rows);
    }

    [Fact]
    public async Task What_belongs_to_another_user_is_an_error()
    {
        var word = NewName("x").Replace(" ", "");
        var x = await AddAll(word);
        using var other = await app.AddUser(NewEmail());
        // It works for the owner, and this puts it in the caches
        foreach (var url in new[] { $"/notes/note/{x["note"]}", $"/notebooks/notebook/{x["notebook"]}", $"/projects/{x["project"]}", $"/projects/tasks/{x["task"]}", $"/trash/{x["trashed"]}" })
            _ = await app.Client.GetPage(url);
        var before = await GetRows();

        foreach (var url in new[]
        {
            $"/notes/note/{x["note"]}", $"/pinned/{x["note"]}", $"/print/note/{x["note"]}", $"/trash/{x["trashed"]}",
            $"/notebooks/notebook/{x["notebook"]}", $"/notebooks/notebook/{x["notebook"]}/{x["note"]}", $"/Notebooks/EditNotebook?id={x["notebook"]}",
            $"/notebooks/picture/{x["notebook"]}/{x["picture"]}",
            $"/projects/{x["project"]}", $"/projects/{x["project"]}/edit", $"/projects/new?parentId={x["project"]}", $"/print/project/{x["project"]}", $"/tasks/board?filter=true&project={x["project"]}",
            $"/projects/tasks/{x["task"]}", $"/projects/tasks/{x["task"]}/notes", $"/hat/{x["hat"]}", $"/hat/{x["hat"]}/edit",
            $"/notes/images/{x["note"]}/{x["image"]}", $"/notes/files/{x["note"]}/{x["file"]}", $"/notes/recordings/{x["note"]}/{x["recording"]}",
        })
        {
            using var response = await other.Get(url);
            Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{url} gave {response.StatusCode}");
            Assert.DoesNotContain(word, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        }

        var ownNote = await AddNote(other, "own");
        var ownTask = await AddTask(other, NewName("own"));
        foreach (var (url, fields) in new (string, Dictionary<string, string>)[]
        {
            ("/Notes/Save", new() { ["Note.Id"] = x["note"], ["Note.Title"] = "stolen" }),
            ("/Notes/AutoSave", new() { ["Note.Id"] = x["note"], ["Note.Title"] = "stolen" }),
            // An own note into the notebook of another
            ("/Notes/Save", new() { ["Note.Id"] = ownNote, ["Note.NotebookId"] = x["notebook"] }),
            ("/Notes/CreateNoteFromModal", new() { ["Title"] = "in", ["SelectedNotebookId"] = x["notebook"] }),
            ("/Notes/Delete", new() { ["Note.Id"] = x["note"] }), ("/Notes/SetPinned", new() { ["noteId"] = x["note"], ["isPinned"] = "false" }),
            ("/trash/Restore", new() { ["noteId"] = x["trashed"] }), ("/trash/DeleteForever", new() { ["noteId"] = x["trashed"] }),
            ("/Notebooks/EditNotebook", new() { ["NotebookId"] = x["notebook"], ["Name"] = "stolen" }),
            ("/Notebooks/DeleteNotebook", new() { ["NotebookId"] = x["notebook"], ["Notes"] = "Delete" }),
            ("/Notebooks/CreateNotebook", new() { ["Title"] = "in", ["SelectedParentNotebookId"] = x["notebook"] }),
            ("/projects/save", new() { ["id"] = x["project"], ["name"] = "stolen" }), ("/projects/delete", new() { ["id"] = x["project"] }),
            ("/projects/save", new() { ["name"] = "in", ["parentId"] = x["project"] }),
            ("/projects/tasks/save", new() { ["id"] = x["task"], ["title"] = "stolen" }), ("/projects/tasks/delete", new() { ["id"] = x["task"] }),
            ("/projects/tasks/setdone", new() { ["id"] = x["task"], ["isDone"] = "true" }),
            ("/projects/tasks/linknote", new() { ["id"] = ownTask, ["noteId"] = x["note"] }),
            ("/tasks/grid/change", new() { ["ids"] = $"{ownTask},{x["task"]}", ["field"] = "Title", ["value"] = "stolen" }),
            ("/tasks/grid/rows", new() { ["ids"] = $"{ownTask},{x["task"]}" }),
            ("/tasks/grid/change", new() { ["ids"] = ownTask, ["field"] = "Project", ["value"] = x["project"] }),
            ("/tasks/board/move", new() { ["id"] = x["task"], ["stage"] = "Done" }),
            ("/hat/save", new() { ["id"] = x["hat"], ["name"] = "stolen" }), ("/hat/delete", new() { ["id"] = x["hat"] }),
            ("/hat/save", new() { ["name"] = "in", ["projectIds"] = x["project"] }),
            ($"/alerts/{x["alert"]}/remove", []), ("/alerts/save", new() { ["noteId"] = ownNote, ["id"] = x["alert"], ["time"] = "2031-01-01T00:00:00", ["timeZone"] = "UTC" }),
            ("/alerts/save", new() { ["noteId"] = x["note"], ["time"] = "2031-01-01T00:00:00", ["timeZone"] = "UTC" }),
            ($"/notes/images/{x["note"]}/{x["image"]}/remove", []), ($"/notes/files/{x["note"]}/{x["file"]}/remove", []),
            // The file of another by way of an own note
            ($"/notes/files/{ownNote}/{x["file"]}/remove", []), ($"/notes/recordings/{x["note"]}/{x["recording"]}/remove", []),
        })
        {
            using var response = await other.Post(url, fields);
            Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{url} {string.Join(", ", fields)} gave {response.StatusCode}");
        }
        using (var file = await other.PostFile($"/notes/files/{x["note"]}", "file", [1], "a.txt"))
            Assert.Equal(HttpStatusCode.Forbidden, file.StatusCode);

        Assert.Equal(before, await GetRows());
        Assert.Equal(1L, await app.Database.Get<long>("select count(*) from project_tasks where id = $1 and project_id = ''", ownTask));
        // The owner still has it
        Assert.Contains(word, await app.Client.GetPage($"/notes/note/{x["note"]}"));

        // Someone who follows a link gets a page, and a script only the message
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/notes/note/{x["note"]}");
        request.Headers.Add("Accept", "text/html,*/*;q=0.8");
        using var page = await other.Http.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, page.StatusCode);
        Assert.Contains("id=\"access-denied\"", await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        // What nobody has is still something else
        using var missing = await other.Get($"/notes/files/{ownNote}/ffffffffffffffffffffffff");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    private static async Task<string> AddNote(Client client, string title, string body = "", string notebookId = "")
    {
        using var response = await client.Post("/Notes/CreateNoteFromModal", new() { ["Title"] = title, ["Body"] = body, ["SelectedNotebookId"] = notebookId });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!.ToString().Split('/').Last();
    }

    private async Task<string> AddTask(Client client, string title)
    {
        using var response = await client.Post("/projects/tasks/add", new() { ["titles"] = title });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return (await app.Database.Get<string>("select id from project_tasks where title = $1", title))!;
    }

    private static readonly string[] _lists =
    [
        "/", "/notes", "/recent", "/notebooks", "/pinned", "/tags", "/projects", "/projects/new", "/tasks", "/tasks/grid", "/tasks/board", "/tasks/time?isAll=true", "/tasks/review", "/trash", "/alerts",
        "/hat/new", "/print/tasks", "/alerts/poll",
    ];

    [Fact]
    public async Task Lists_only_have_what_is_of_the_user()
    {
        var word = NewName("y").Replace(" ", "");
        var x = await AddAll(word);
        using var other = await app.AddUser(NewEmail());
        var otherWord = NewName("z").Replace(" ", "");

        // Both ways, and twice: the first one fills the caches
        for (var i = 0; i < 2; i++)
        {
            foreach (var url in _lists)
            {
                _ = await app.Client.GetPage(url);
                Assert.DoesNotContain(word, await other.GetPage(url));
            }
        }
        // The page repeats what was searched
        Assert.DoesNotContain(x["note"], await other.GetPage($"/search?q={word}"));
        Assert.Contains(x["note"], await app.Client.GetPage($"/search?q={word}"));
        Assert.DoesNotContain($"hat {word}", await other.GetPage((await other.Get("/hat")).Headers.Location!.ToString()));
        using (var tag = await other.Get($"/tags/notes?tag=tag-{word}"))
            Assert.Equal(HttpStatusCode.Redirect, tag.StatusCode);

        _ = await other.Post("/Notebooks/CreateNotebook", new() { ["Title"] = $"notebook {otherWord}" });
        var note = await AddNote(other, $"note {otherWord}");
        _ = await AddTask(other, $"task {otherWord}");
        foreach (var url in new[] { "/notes", "/notebooks", "/tasks" })
        {
            Assert.Contains(otherWord, await other.GetPage(url));
            Assert.DoesNotContain(otherWord, await app.Client.GetPage(url));
        }
        // Everyone has an Inbox
        Assert.Equal(1L, await app.Database.Get<long>("select count(*) from notes n join notebooks b on b.id = n.notebook_id and b.user_id = n.user_id and b.is_inbox where n.id = $1", note));

        // Emptying the trash is only about the own one
        _ = await other.TrashAll(note);
        Assert.Null(await app.GetNote<string>(note, "id"));
        Assert.NotNull(await app.GetNote<string>(x["trashed"], "id"));
    }

    private static async Task<string> GetKey(Client client)
    {
        _ = await client.Post("/settings/api-keys", new() { ["Name"] = "key", ["HasFullAccess"] = "true" });
        return Regex.Match(await client.GetPage("/settings/api-keys"), "value=\"(fn_[A-Za-z0-9]{43})\"").Groups[1].Value;
    }

    [Fact]
    public async Task A_key_only_opens_what_is_of_its_user()
    {
        var word = NewName("k").Replace(" ", "");
        var x = await AddAll(word);
        var email = NewEmail();
        using var other = await app.AddUser(email);
        var key = await GetKey(other);
        var before = await GetRows();

        foreach (var url in new[] { "/api/Notebook/GetNotebooks", "/api/Notebook/GetNotebookHierarchy", "/api/Trash/GetNotes", "/api/Task/GetChoices", "/api/Alert" })
        {
            using var response = await Client.Api(app.Address, HttpMethod.Get, url, key);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.DoesNotContain(word, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        }
        foreach (var (method, url, body) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Get, $"/api/Note/GetNoteById/{x["note"]}", null), (HttpMethod.Get, $"/api/Note/GetNotes?notebookId={x["notebook"]}", null),
            (HttpMethod.Get, $"/api/Notebook/GetNotebookById/{x["notebook"]}", null),
            (HttpMethod.Put, "/api/Note/UpdateNote", new { id = x["note"], title = "stolen" }), (HttpMethod.Put, "/api/Notebook/UpdateNotebook", new { id = x["notebook"], name = "stolen" }),
            (HttpMethod.Delete, $"/api/Note/DeleteNote?key={x["note"]}", null), (HttpMethod.Delete, $"/api/Notebook/DeleteNotebook?key={x["notebook"]}", null),
            (HttpMethod.Post, "/api/Note/CreateNote", new { title = "in", notebookId = x["notebook"] }),
            (HttpMethod.Post, "/api/Task/CreateTask", new { title = "in", projectId = x["project"] }), (HttpMethod.Post, $"/api/Alert/{x["alert"]}/dismiss?ring=1", new { }),
        })
        {
            using var response = await Client.Api(app.Address, method, url, key, body);
            Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{method} {url} gave {response.StatusCode}");
        }
        Assert.Equal(before, await GetRows());

        var title = NewName("api");
        using (var added = await Client.Api(app.Address, HttpMethod.Post, "/api/Note/CreateNote", key, new { title }))
            Assert.Equal(HttpStatusCode.OK, added.StatusCode);
        Assert.Equal(email, await app.Database.Get<string>("select email from users where id = (select user_id from notes where title = $1)", title));

        // Without the account the key is worth nothing
        var id = (await app.Database.Get<string>("select id from users where email = $1", email))!;
        _ = await app.Client.Post("/settings/accounts/active", new() { ["id"] = id, ["isActive"] = "false" });
        using var off = await Client.Api(app.Address, HttpMethod.Get, "/api/Note/GetNotes", key);
        Assert.Equal(HttpStatusCode.Unauthorized, off.StatusCode);
    }

    [Fact]
    public async Task Only_the_administrator_changes_the_app()
    {
        using var other = await app.AddUser(NewEmail());
        foreach (var url in new[] { "/scheduletasks", "/settings/accounts" })
        {
            using var response = await other.Get(url);
            Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{url} gave {response.StatusCode}");
        }
        foreach (var url in new[]
        {
            "/settings", "/settings/email", "/settings/email/test", "/settings/storage", "/settings/storage/move", "/scheduletasks/save", "/scheduletasks/run", "/scheduletasks/secondfolder",
            "/settings/accounts", "/settings/accounts/active", "/settings/accounts/password",
        })
        {
            using var response = await other.Post(url, new() { ["AppName"] = "stolen" });
            Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{url} gave {response.StatusCode}");
        }

        var settings = await other.GetPage("/settings");
        Assert.Contains("/settings/api-keys", settings);
        foreach (var text in new[] { "settings-form", "id=\"email\"", "id=\"storage\"", "/settings/accounts", "/scheduletasks" })
            Assert.DoesNotContain(text, settings, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("/scheduletasks", await app.Client.GetPage("/settings"), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Accounts()
    {
        var email = NewEmail();
        async Task<string> Create(string address, string password, string repeated)
        {
            using var response = await app.Client.Post("/settings/accounts", new() { ["Email"] = address, ["Password"] = password, ["ConfirmPassword"] = repeated });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await response.Content.ReadAsStringAsync();
        }
        Assert.Contains("Use at least 8", await Create(email, "short", "short"));
        Assert.Contains("not the same", await Create(email, PASSWORD, PASSWORD + "x"));
        Assert.Contains("Enter an email", await Create("nobody", PASSWORD, PASSWORD));
        Assert.Contains("already an account", await Create(App.EMAIL.ToUpperInvariant(), PASSWORD, PASSWORD));
        Assert.Null(await app.Database.Get<string>("select id from users where email = $1", email));

        using var other = await app.AddUser(email);
        var id = (await app.Database.Get<string>("select id from users where email = $1", email))!;
        Assert.False(await app.Database.Get<bool>("select is_admin from users where id = $1", id));
        _ = await other.GetPage("/notes");

        // Off: at once, and the notes stay
        var note = await AddNote(other, "kept");
        _ = await app.Client.Post("/settings/accounts/active", new() { ["id"] = id, ["isActive"] = "false" });
        using (var response = await other.Get("/notes"))
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.False(await app.CreateClient().SignIn(email, PASSWORD));
        Assert.NotNull(await app.GetNote<string>(note, "id"));

        // On, with another password
        _ = await app.Client.Post("/settings/accounts/active", new() { ["id"] = id, ["isActive"] = "true" });
        _ = await app.Client.Post("/settings/accounts/password", new() { ["id"] = id, ["password"] = "short" });
        Assert.Contains("wasn&#x27;t changed", await app.Client.GetPage("/settings/accounts"));
        _ = await app.Client.Post("/settings/accounts/password", new() { ["id"] = id, ["password"] = "a-new-password" });
        Assert.False(await app.CreateClient().SignIn(email, PASSWORD));
        Assert.True(await app.CreateClient().SignIn(email, "a-new-password"));

        // The administrator can't be locked out
        var adminId = (await app.Database.Get<string>("select id from users where is_admin"))!;
        using (var response = await app.Client.Post("/settings/accounts/active", new() { ["id"] = adminId, ["isActive"] = "false" }))
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        _ = await app.Client.GetPage("/notes");
    }

    [Fact]
    public async Task Two_users_can_import_the_same_export()
    {
        var word = NewName("e").Replace(" ", "");
        var x = await AddAll(word);
        var (linkedNote, linkedTask) = await app.AddLinkedLine($"line {word}", x["project"]);
        _ = await app.SaveNote(linkedNote, $"linked {word}", $"<p><a href=\"/notes/note/{x["note"]}\">link</a></p><ul class=\"checklist\"><li data-task=\"{linkedTask}\">line {word}</li></ul>");
        byte[] export;
        using (var response = await app.Client.Get("/Notes/Export"))
            export = await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
        var before = await GetRows();
        var email = NewEmail();
        using var other = await app.AddUser(email);
        var appName = await app.Database.Get<string>("select string_agg(x::text, ',' order by id) from settings x");

        Task<long> Count(string table, string column) => app.Database.Get<long>(
            $"select count(*) from {table} where {column} like '%' || $1 and user_id = (select id from users where email = $2)", word, email);
        // The second time there is nothing new
        for (var i = 0; i < 2; i++)
        {
            using var response = await other.PostFile("/Notes/Import", "file", export, "export.zip", new() { ["withSettings"] = "true" });
            Assert.Contains(i == 0 ? "Import finished" : "There was nothing new", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            Assert.Equal((2L, 1L, 1L, 2L, 1L), (await Count("notes", "title"), await Count("notebooks", "name"), await Count("projects", "name"), await Count("project_tasks", "title"), await Count("hats", "name")));
        }
        Assert.Equal(before, await GetRows());
        // Not for someone who isn't the administrator
        Assert.Equal(appName, await app.Database.Get<string>("select string_agg(x::text, ',' order by id) from settings x"));

        // The links go to the own ones
        Assert.Equal(1L, await app.Database.Get<long>("""
            select count(*) from notes n
            join notes other on other.user_id = n.user_id and other.title = 'note ' || $1 and n.body like '%/notes/note/' || other.id || '%'
            join project_tasks t on t.user_id = n.user_id and n.body like '%data-task="' || t.id || '"%' and n.id = any(t.note_ids)
            where n.title = 'linked ' || $1 and n.user_id = (select id from users where email = $2)
            """, word, email));
    }

    [Fact]
    public async Task Two_users_can_import_the_same_tasks_in_a_hat()
    {
        var (project, task) = (NewName("project"), NewName("task"));
        var export = new HatExport();
        var projectId = export.Add("Project", new { Title = project });
        var taskId = export.Add("TaskItem", new { Title = task, ProjectId = projectId, IsRecurring = true, RecurringCooldownTimeframeId = 4, RecurringCooldownTimeAmount = 1 });
        _ = export.Add("RecurringTaskHistory", new { TaskItemId = taskId, CompletedOnUtc = "2026-01-01T00:00:00" });
        using var other = await app.AddUser(NewEmail());

        foreach (var client in new[] { app.Client, other, other, app.Client })
        {
            using var response = await client.PostFile("/projects/import", "file", export.Content, "Results.csv", new() { ["timeZone"] = "UTC" });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        Assert.Equal("2|2|2", await app.Database.Get<string>("""
            select concat_ws('|', count(*), count(distinct t.user_id), (select count(*) from task_completions c where c.task_id in (select id from project_tasks where title = $1)))
            from project_tasks t join projects p on p.id = t.project_id and p.user_id = t.user_id where t.title = $1 and p.name = $2
            """, task, project));
    }

    [Fact]
    public async Task Moving_the_files_is_for_the_files_of_everyone()
    {
        using var other = await app.AddUser(NewEmail());
        var note = await AddNote(other, "with a file");
        _ = await other.PostFile($"/notes/files/{note}", "file", [7, 8, 9], "a.bin");
        var id = (await app.Database.Get<string>("select id from note_files where note_id = $1", note))!;

        foreach (var inDatabase in new[] { "true", "false" })
        {
            _ = await app.Client.Post("/settings/storage", new() { ["inDatabase"] = inDatabase, ["folder"] = "" });
            _ = await app.Client.Post("/settings/storage/move", []);
            Assert.Equal(inDatabase == "true", await app.Database.Get<bool>("select content is not null from note_files where id = $1", id));
            Assert.Equal(inDatabase == "false", File.Exists(Path.Combine(app.GetFilesFolder(), id)));
            using var response = await other.Get($"/notes/files/{note}/{id}");
            Assert.Equal([7, 8, 9], await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        }
    }
}

file static class ClientExtensions
{
    /// <summary>Puts a note in the trash, and empties it</summary>
    public static async Task<HttpResponseMessage> TrashAll(this Client client, string noteId)
    {
        _ = await client.Post("/Notes/Delete", new() { ["Note.Id"] = noteId });
        return await client.Post("/trash/Empty", []);
    }
}
