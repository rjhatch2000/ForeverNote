using ForeverNote.Tests.Infrastructure;
using System.Net;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

using System.IO.Compression;
using System.Text;

namespace ForeverNote.Tests.Web;

/// <summary>
/// Has its own app, because an export has all notes
/// </summary>
public class ExportImportTests(OwnApp app) : IClassFixture<OwnApp>
{
    private async Task<string> Import(byte[] content)
    {
        using var response = await app.Client.PostFile("/Notes/Import", "file", content, "export.zip");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    [Fact]
    public async Task What_was_exported_can_be_imported_again()
    {
        var parentName = NewName("Work: a/b");
        var parent = await app.AddNotebook(parentName, description: "About work");
        var child = await app.AddNotebook(NewName("Child"), parent);
        var title = NewName("Note?");
        var id = await app.AddHtmlNote(title, "<p>text</p>", child);
        _ = await app.Client.PostFile($"/notes/images/{id}", "file", CreateImage(20, 10), "a.png");
        _ = await app.Client.PostFile("/Notebooks/EditNotebook", "Picture", CreateImage(20, 20), "p.png", new() { ["NotebookId"] = parent, ["Name"] = parentName });
        var recording = CreateRecording();
        _ = await app.AddRecording(id, "Call: 14:05", recording, duration: 65);
        // Two with the same name, and one of which the extension isn't one
        _ = await app.AddFile(id, "bill.pdf", [1, 2, 3]);
        _ = await app.AddFile(id, "bill.pdf", [4, 5]);
        _ = await app.AddFile(id, "a: b.c d?", [6]);
        var trashed = await app.AddNote(NewName("Trashed"), notebookId: child);
        _ = await app.TrashNote(trashed);

        using var response = await app.Client.Get("/Notes/Export");
        var export = await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
        using (var zip = new ZipArchive(new MemoryStream(export)))
        {
            Assert.All(zip.Entries, x => Assert.DoesNotMatch("[<>:\"|?*\\\\]", x.FullName));
            Assert.DoesNotContain(zip.Entries, x => x.FullName.Contains("Trashed"));
            Assert.NotNull(zip.GetEntry("index.html"));
            Assert.Single(zip.Entries, x => x.FullName.EndsWith(" files/bill (2).pdf"));
        }

        // Nothing twice
        _ = await Import(export);
        Assert.Equal(1L, await app.Database.Get<long>("select count(*) from notes where title = $1", title));

        _ = await app.Client.Post("/Notebooks/DeleteNotebook", new() { ["NotebookId"] = parent, ["Notes"] = "Delete" });
        Assert.Null(await app.GetNote<string>(id, "id"));

        Assert.Contains("Import finished", await Import(export));
        Assert.Equal("<p>text</p>", await app.GetNote<string>(id, "body"));
        Assert.Equal(1, await app.GetNote<int>(id, "jsonb_array_length(note_pictures)"));
        var recordingId = await app.Database.Get<string>("select id from note_recordings where note_id = $1 and title = 'Call: 14:05' and duration_seconds = 65", id);
        Assert.Equal(recording, await File.ReadAllBytesAsync(Path.Combine(app.GetFilesFolder(), recordingId!), TestContext.Current.CancellationToken));
        var files = (await app.Database.Get<string>("select string_agg(name || '=' || id, '|' order by name, size desc) from note_files where note_id = $1", id))!
            .Split('|').Select(x => x.Split('=')).Select(x => $"{x[0]}={Convert.ToHexString(File.ReadAllBytes(Path.Combine(app.GetFilesFolder(), x[1])))}");
        Assert.Equal("a: b.c d?=06, bill.pdf=010203, bill.pdf=0405", string.Join(", ", files));
        Assert.Equal(child, await app.GetNote<string>(id, "notebook_id"));
        Assert.Equal(parent, await app.GetNotebook<string>(child, "parent_notebook_id"));
        Assert.Equal("About work", await app.GetNotebook<string>(parent, "description"));
        Assert.False(string.IsNullOrEmpty(await app.GetNotebook<string>(parent, "picture_id")));
    }

    private const string TABLES = "projects, project_tasks, task_completions, hats, bingo_cards, note_alerts";

    /// <summary>
    /// All rows of a table as they are, except when they were last changed
    /// </summary>
    private Task<string?> GetRows(string table, string without = "") => app.Database.Get<string>(
        $"select coalesce(string_agg((to_jsonb(x) - '{{updated_on_utc,generic_attributes{without}}}'::text[])::text, E'\\n' order by (to_jsonb(x) - '{{id}}'::text[])::text), '') from {table} x");

    [Fact]
    public async Task Projects_tasks_alerts_and_settings()
    {
        var notebook = await app.AddNotebook(NewName("Plans"));
        var note = await app.AddNote(NewName("Colors"), "x", notebook);
        var projectName = NewName("Paint: a/b");
        var project = await app.AddProject(projectName, new() { ["description"] = "In <spring>", ["notebookId"] = notebook, ["tags"] = "home" });
        _ = await app.AddProject("Inside", new() { ["parentId"] = project });
        // Another one with the same name
        _ = await app.AddProject("Inside");
        var other = await app.AddTask(NewName("Buy"), "", "Next", "S");
        var linked = (await app.AddTasksFromNote(note, "Choose", project))[0];
        _ = await app.Client.Post("/projects/tasks/save", new()
        {
            ["id"] = linked, ["projectId"] = project, ["priority"] = "Urgent", ["effort"] = "XL", ["description"] = "Two\nlines <b>", ["dueOn"] = "2031-02-03",
            ["isWaitingOn"] = "true", ["waitingFor"] = "Sam", ["tags"] = "home, wall",
        });
        var daily = await app.AddTask(NewName("Stretch"));
        _ = await app.Client.Post("/projects/tasks/save", new() { ["id"] = daily, ["repeatUnit"] = "on", ["repeatCount"] = "1" });
        var weekly = await app.AddTask(NewName("Sweep"));
        _ = await app.Client.Post("/projects/tasks/save", new() { ["id"] = weekly, ["repeatUnit"] = "w", ["repeatCount"] = "2" });
        await app.SetTask(weekly, "setdone", "isDone", "true");
        var trashed = await app.AddTask(NewName("Trashed"));
        _ = await app.Client.Post("/projects/tasks/delete", new() { ["id"] = trashed });
        _ = await app.Client.Post("/hat/save", new() { ["name"] = "Small", ["projectIds"] = project, ["priorities"] = "Urgent", ["efforts"] = "XL", ["isToDo"] = "false" });
        await app.Database.Execute("insert into bingo_cards (id, user_id, size, task_ids, created_on_utc, updated_on_utc) values ('0123456789abcdef01234567', (select id from users), 3, array[$1,'','','','','','','',''], now(), now())", other);
        _ = await app.AddAlert(note, DateTime.UtcNow.AddDays(3), "Now", "2w", 1);
        var past = await app.AddAlert(note, DateTime.UtcNow.AddDays(2), "Late", "", 2);
        var pastWeekly = await app.AddAlert(note, DateTime.UtcNow.AddDays(2), "Weekly", "1w", 2);
        _ = await app.Client.Post("/tasks/rewards/save", new() { ["every"] = "2" });
        await app.SetTask(other, "setdone", "isDone", "true");
        await app.SetTask(daily, "setdone", "isDone", "true");
        await app.SetTask(linked, "setdone", "isDone", "true");
        var rewards = await app.Client.GetPage("/tasks/rewards/status");
        _ = await app.Client.Post("/settings", new() { ["AppName"] = "My notes", ["ShowNotesOfNotebooksInside"] = "false", ["MaxImageMegabytes"] = "33", ["ImageHeight"] = "240" });

        // The completions of the trashed one don't matter, and neither does it
        await app.Database.Execute("delete from project_tasks where id = $1", trashed);
        string[] tables = ["projects", "project_tasks", "hats"];
        async Task<string> GetAll() => string.Join("\n", await Task.WhenAll(tables.Select(x => GetRows(x, x == "hats" ? ",created_on_utc" : "")))) + "\n" + await GetRows("task_completions", ",id,created_on_utc") + "\n" + await GetRows("bingo_cards", ",id") + "\n" + await GetRows("note_alerts", ",id,created_on_utc");
        var before = await GetAll();
        async Task<byte[]> Export()
        {
            using var response = await app.Client.Get("/Notes/Export");
            return await response.Content.ReadAsByteArrayAsync();
        }
        var export = await Export();
        using (var zip = new ZipArchive(new MemoryStream(export)))
        {
            string Read(string end)
            {
                using var reader = new StreamReader(Assert.Single(zip.Entries, x => x.FullName.EndsWith(end)).Open());
                return reader.ReadToEnd();
            }
            var page = Read("Projects/" + projectName.Replace(':', '-').Replace('/', '-') + ".html");
            Assert.Contains("In &lt;spring&gt;", page);
            Assert.NotEmpty(Read(" - Inside.html"));
            Assert.Contains("Priority: Urgent, Effort: XL, Due: 2031-02-03, Waiting on: Sam, Tags: home, wall", page);
            // The link to the note works
            var link = Uri.UnescapeDataString(System.Text.RegularExpressions.Regex.Match(page, "<a href=\"\\.\\./([^\"]+)\"").Groups[1].Value);
            Assert.NotNull(zip.GetEntry(link));
            Assert.Contains("Every 2 weeks, Now", Read(link));
            Assert.Contains("Tasks%20without%20a%20project.html", Read("index.html"));
            Assert.DoesNotContain("Trashed", Read("notes.json"));
        }

        // Nothing twice, and settings only when asked
        _ = await Import(export);
        Assert.Equal(before, await GetAll());
        _ = await app.Client.Post("/settings", new() { ["AppName"] = "Other", ["ShowNotesOfNotebooksInside"] = "true", ["MaxImageMegabytes"] = "5", ["ImageHeight"] = "90" });
        _ = await Import(export);
        Assert.Contains("<title>Other", (await app.Client.GetPage("/")).Replace("Home - ", ""));

        await app.Database.Execute($"truncate {TABLES}");
        await app.Database.Execute("delete from notes where id = $1", note);
        await app.Client.Post("/tasks/rewards/save", new() { ["every"] = "7" });
        using (var response = await app.Client.PostFile("/Notes/Import", "file", export, "export.zip", new() { ["withSettings"] = "true" }))
            Assert.Contains("The settings of the file are used now", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(before, await GetAll());
        Assert.Equal(rewards, await app.Client.GetPage("/tasks/rewards/status"));
        Assert.Contains("value=\"33\"", await app.Client.GetPage("/settings"));
        Assert.Contains("value=\"My notes\"", await app.Client.GetPage("/settings"));

        // Alerts of which the time has passed since don't all go off now
        await app.Database.Execute("update note_alerts set start_on_utc = now() - interval '10 days', next_on_utc = now() - interval '3 days' where message <> 'Now'");
        export = await Export();
        await app.Database.Execute("truncate note_alerts");
        await app.Database.Execute("delete from notes where id = $1", note);
        Assert.Contains("because their time has passed: 1 alert<", await Import(export));
        Assert.Equal("Late:,Now:f,Weekly:f", await app.Database.Get<string>("select string_agg(message || ':' || coalesce((next_on_utc < now())::text::char(1), ''), ',' order by message) from note_alerts"));
        Assert.DoesNotContain("Late", await app.Client.GetPage("/alerts/poll"));
        Assert.Contains("Passed", await app.Client.GetPage("/alerts"));
    }

    static byte[] Zip(string name, string content)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
        using (var entry = zip.CreateEntry(name).Open())
            entry.Write(Encoding.UTF8.GetBytes(content));
        return stream.ToArray();
    }

    [Fact]
    public async Task An_older_file_or_one_that_was_changed_by_hand()
    {
        // From before there were projects
        var title = NewName();
        var page = await Import(Zip("notes.json", $$"""{"format":"ForeverNote","version":1,"notebooks":[],"notes":[{"title":"{{title}}","body":"x"}]}"""));
        Assert.Contains("Added: 1 note<", page);

        var (here, trashed) = (await app.AddProject(NewName("Garden")), await app.AddProject(NewName("Old")));
        var name = await app.Database.Get<string>("select name from projects where id = $1", here);
        var inTrash = await app.AddTask(NewName(), trashed);
        _ = await app.Client.Post("/projects/delete", new() { ["id"] = trashed });
        Assert.True(await app.Database.Get<bool>("select is_deleted from projects where id = $1", trashed));
        var task = NewName("Task");
        page = await Import(Zip("notes.json", $$"""
            {"format":"ForeverNote","version":1,"notes":null,"hats":[null],"bingo":{"size":9,"taskIds":["x"]},
             "projects":[null,{"id":"a","name":" {{name!.ToUpperInvariant()}} "},{"id":"{{trashed}}","name":"Old"}],
             "tasks":[null,{"id":"../x","projectId":"a","title":"{{task}}\n2\u0000","priority":"99","effort":"Huge","repeat":"soon","tags":null,"noteIds":["gone",null],"completions":[null]},
                      {"projectId":"{{trashed}}","title":"hidden"},{"id":"{{inTrash}}","title":"in it"}]}
            """));
        Assert.Contains("Added: 1 task<", page);
        Assert.Contains("0 notes, 2 tasks<", page);
        Assert.Equal($"{task} 2|{here}|0|0|0|t", await app.Database.Get<string>(
            "select concat_ws('|', title, project_id, priority, effort, cardinality(note_ids), repeat is null and id ~ '^[0-9a-f]{24}$') from project_tasks where title like $1", task + "%"));
        Assert.Equal(0L, await app.Database.Get<long>("select count(*) from project_tasks where title = 'hidden'"));
    }

    [Fact]
    public async Task Other_files_are_refused()
    {
        var count = await app.Database.Get<long>("select count(*) from notes");
        foreach (var content in new[]
        {
            "not a zip"u8.ToArray(), Zip("a.txt", "a"), Zip("notes.json", "{"), Zip("notes.json", "{\"format\":\"Other\"}"),
            Zip("notes.json", "{\"format\":\"ForeverNote\",\"version\":999}"),
        })
        {
            Assert.DoesNotContain("Import finished", await Import(content));
        }
        Assert.Equal(count, await app.Database.Get<long>("select count(*) from notes"));
    }
}
