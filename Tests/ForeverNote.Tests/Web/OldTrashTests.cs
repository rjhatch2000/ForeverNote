using ForeverNote.Tests.Infrastructure;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// What is in the trash for 45 days is deleted forever
/// </summary>
public class OldTrashTests(OwnAppWithTasks app) : IClassFixture<OwnAppWithTasks>
{
    private Task<bool> Exists(string table, string id) => app.Database.Get<bool>($"select exists (select 1 from {table} where id = $1)", id);

    private Task SetDays(string table, string id, double days) =>
        app.Database.Execute($"update {table} set deleted_on_utc = now() - $2 * interval '1 day' where id = $1 and is_deleted", id, days);

    // Like the button on the page of the administrator
    private async Task RunTask()
    {
        const string SELECT = "select {0} from schedule_tasks where type like '%EmptyTrash%'";
        // It also runs by itself after the start
        await WaitFor(() => app.Database.Get<bool>("select exists (" + string.Format(SELECT, 1) + " and last_success_utc is not null)"), seconds: 30);
        var before = await app.Database.Get<DateTime>(string.Format(SELECT, "last_success_utc"));
        _ = await app.Client.Post("/scheduletasks/run", new() { ["taskId"] = (await app.Database.Get<string>(string.Format(SELECT, "id")))! });
        await WaitFor(async () => await app.Database.Get<DateTime>(string.Format(SELECT, "last_success_utc")) > before);
    }

    [Fact]
    public async Task Notes_are_deleted_after_45_days_with_their_files()
    {
        var old = await app.AddNote(NewName());
        var fileId = await app.AddFile(old, "old.txt", [1, 2, 3]);
        var recent = await app.AddNote(NewName());
        var kept = await app.AddNote(NewName());
        _ = await app.TrashNote(old);
        _ = await app.TrashNote(recent);
        await SetDays("notes", old, 45.01);
        await SetDays("notes", recent, 44.9);

        await RunTask();

        Assert.False(await Exists("notes", old));
        Assert.False(await Exists("note_files", fileId));
        Assert.True(await Exists("notes", recent));
        Assert.True(await Exists("notes", kept));
    }

    [Fact]
    public async Task Also_those_of_other_users_when_the_administrator_starts_it()
    {
        var other = await app.AddUser($"{NewName("other").Replace(' ', '-')}@example.com");
        var title = NewName();
        using var response = await other.Post("/Notes/CreateNoteFromModal", new() { ["Title"] = title, ["Body"] = "", ["SelectedNotebookId"] = "", ["Tags"] = "" });
        var id = (await app.Database.Get<string>("select id from notes where title = $1", title))!;
        _ = await other.Post("/Notes/Delete", new() { ["Note.Id"] = id }, $"/notes/note/{id}");
        await SetDays("notes", id, 46);

        await RunTask();

        Assert.False(await Exists("notes", id));
    }

    [Fact]
    public async Task Projects_go_with_what_is_in_them_but_not_with_what_was_deleted_later()
    {
        var project = await app.AddProject(NewName());
        var inside = await app.AddProject(NewName(), new() { ["parentId"] = project });
        var task = await app.AddTask(NewName(), project);
        var insideTask = await app.AddTask(NewName(), inside);
        var laterTask = await app.AddTask(NewName(), project);
        var oldTask = await app.AddTask(NewName());
        var keptTask = await app.AddTask(NewName());
        foreach (var id in new[] { laterTask, oldTask })
            _ = await app.Client.Post("/projects/tasks/delete", new() { ["id"] = id }, "/tasks");
        _ = await app.Client.Post("/projects/delete", new() { ["id"] = project }, $"/projects/{project}");
        Assert.Contains(project, await app.Client.GetPage("/trash"));
        await SetDays("projects", project, 46);
        await SetDays("project_tasks", oldTask, 46);
        await SetDays("project_tasks", laterTask, 3);

        await RunTask();

        Assert.False(await Exists("projects", project));
        Assert.False(await Exists("projects", inside));
        Assert.False(await Exists("project_tasks", task));
        Assert.False(await Exists("project_tasks", insideTask));
        Assert.False(await Exists("project_tasks", oldTask));
        Assert.True(await Exists("project_tasks", laterTask));
        Assert.True(await Exists("project_tasks", keptTask));
    }

    [Fact]
    public async Task The_days_start_again_after_a_restore()
    {
        var id = await app.AddNote(NewName());
        Assert.True(await app.GetNote<bool>(id, "deleted_on_utc is null"));
        _ = await app.TrashNote(id);
        await SetDays("notes", id, 40);
        Assert.Contains("Deleted forever in 5 days", await app.Client.GetPage("/trash"));

        _ = await app.Client.Post("/trash/Restore", new() { ["noteId"] = id });
        Assert.True(await app.GetNote<bool>(id, "deleted_on_utc is null"));

        _ = await app.TrashNote(id);
        var page = await app.Client.GetPage($"/trash/{id}");
        Assert.Contains("Deleted forever in 45 days", page);
        Assert.Contains("for 45 days is deleted forever", await app.Client.GetPage("/trash"));
    }

    [Fact]
    public async Task Notes_of_a_deleted_notebook_have_a_date_too()
    {
        var notebookId = await app.AddNotebook(NewName());
        var id = await app.AddNote(NewName(), notebookId: notebookId);
        _ = await app.Client.Post("/Notebooks/DeleteNotebook", new() { ["NotebookId"] = notebookId, ["Notes"] = "Trash" });

        Assert.True(await app.GetNote<bool>(id, "deleted_on_utc > now() - interval '1 minute'"));
    }
}
