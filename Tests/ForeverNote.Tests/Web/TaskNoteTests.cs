using ForeverNote.Tests.Infrastructure;
using System.Net;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// Notes and checklist lines that became tasks. Has its own app, because it counts what is in the menu.
/// </summary>
public class TaskNoteTests(OwnApp app) : IClassFixture<OwnApp>
{
    private async Task<int> GetTaskCount() => int.Parse(Regex.Match(await app.Client.GetPage("/tags"), @"Tasks \((\d+)\)").Groups[1].Value);

    private async Task<string> GetList(string url) => (await app.Client.GetPage(url)).Split("class=\"app-content-header\"").Last();

    private async Task<bool> IsLineDone(string noteId) => (await app.GetNote<string>(noteId, "body"))!.Contains("checked");

    private Task<HttpResponseMessage> Post(string action, string id, string noteId = "") =>
        app.Client.Post($"/projects/tasks/{action}", new() { ["id"] = id, ["noteId"] = noteId });

    [Fact]
    public async Task Make_tasks_of_a_note()
    {
        var title = NewName("Ideas");
        var noteId = await app.AddNote(title);
        var projectId = await app.AddProject(NewName());

        var ids = await app.AddTasksFromNote(noteId, "one\r\ntwo", projectId, "2031-02-03");

        Assert.Equal(2, ids.Length);
        Assert.Equal($"one|{projectId}|2031-02-03", await app.Database.Get<string>("select concat_ws('|', title, project_id, due_on) from project_tasks where id = $1", ids[0]));
        Assert.Equal($"two|{projectId}", await app.Database.Get<string>("select concat_ws('|', title, project_id, due_on) from project_tasks where id = $1", ids[1]));
        var note = await GetList($"/notes/note/{noteId}");
        Assert.All(ids, x => Assert.Contains($"href=\"/projects/tasks/{x}\"", note));
        Assert.Contains($"href=\"/notes/note/{noteId}\"", (await GetList($"/projects/tasks/{ids[0]}")).Split("id=\"task-notes\"")[1]);

        using var gone = await app.Client.Post("/projects/tasks/fromnote", new() { ["noteId"] = "nope", ["titles"] = "a" });
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [Fact]
    public async Task A_line_that_became_a_task_is_counted_and_shown_once()
    {
        var line = NewName("line");
        var before = await GetTaskCount();

        var (noteId, _) = await app.AddLinkedLine(line);

        // And the other line of the note
        Assert.Equal(before + 2, await GetTaskCount());
        Assert.Equal(1, Regex.Count(await GetList("/tasks"), $"class=\"task-text text-break\">{line}<"));
        Assert.DoesNotContain($"data-note-id=\"{noteId}\" data-index=\"0\"", await GetList("/tasks"));
    }

    [Fact]
    public async Task The_task_decides_whether_its_line_is_done()
    {
        var line = NewName("line");
        var (noteId, taskId) = await app.AddLinkedLine(line);

        using (var response = await app.Client.Post("/projects/tasks/setdone", new() { ["id"] = taskId, ["isDone"] = "true", ["noteId"] = noteId }))
            Assert.Matches("\"noteVersion\":\"[0-9A-F]{32}\"", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.True(await IsLineDone(noteId));
        Assert.Contains($"\u2611 {line}", await app.GetNote<string>(noteId, "body_text"));

        // An old copy of the text doesn't undo it
        _ = await app.SaveNote(noteId, "Linked", $"<ul class=\"checklist\"><li data-task=\"{taskId}\">{line}</li></ul>");
        Assert.True(await IsLineDone(noteId));

        // Also with the form of the task
        _ = await app.Client.Post("/projects/tasks/save", new() { ["id"] = taskId, ["title"] = line });
        Assert.False(await IsLineDone(noteId));
    }

    [Fact]
    public async Task A_page_that_was_open_can_still_save_after_the_task_was_done_elsewhere()
    {
        var (noteId, taskId) = await app.AddLinkedLine(NewName("line"));
        var version = Regex.Match(await app.Client.GetPage($"/notes/note/{noteId}"), "name=\"Version\" value=\"([0-9A-F]+)\"").Groups[1].Value;
        async Task<HttpStatusCode> SaveOld(string text)
        {
            using var response = await app.Client.Post("/Notes/AutoSave", new()
            {
                ["Note.Id"] = noteId, ["Note.Title"] = "Linked", ["Note.BodyIsHtml"] = "true", ["Version"] = version, ["EditorId"] = "other", ["SaveNumber"] = "1",
                ["Note.Body"] = $"<ul class=\"checklist\"><li data-task=\"{taskId}\">line</li><li>{text}</li></ul>",
                ["Note.NotebookId"] = (await app.GetNote<string>(noteId, "notebook_id"))!,
            });
            return response.StatusCode;
        }

        await app.SetTask(taskId, "setdone", "isDone", "true");
        Assert.Equal(HttpStatusCode.OK, await SaveOld("more"));
        Assert.Contains("more", await app.GetNote<string>(noteId, "body"));
        Assert.True(await IsLineDone(noteId));

        // Another text is still a reason to ask
        _ = await app.SaveNote(noteId, "Linked", "<p>changed</p>");
        Assert.Equal(HttpStatusCode.Conflict, await SaveOld("again"));
    }

    [Fact]
    public async Task Without_its_task_the_line_is_an_ordinary_one()
    {
        var (noteId, taskId) = await app.AddLinkedLine(NewName("line"));
        async Task<bool> IsInList() => (await GetList("/tasks")).Contains($"data-note-id=\"{noteId}\" data-index=\"0\"");

        Assert.False(await IsInList());
        _ = await Post("delete", taskId);
        Assert.True(await IsInList());
        _ = await app.Client.Post("/trash/RestoreTask", new() { ["id"] = taskId });
        Assert.False(await IsInList());

        // What is done stays done, and what was checked in the meantime doesn't count
        await app.SetTask(taskId, "setdone", "isDone", "true");
        _ = await Post("delete", taskId);
        Assert.True(await IsLineDone(noteId));
        _ = await app.SaveNote(noteId, "Linked", (await app.GetNote<string>(noteId, "body"))!.Replace("checked", ""));
        Assert.False(await IsLineDone(noteId));
        _ = await app.Client.Post("/trash/RestoreTask", new() { ["id"] = taskId });
        Assert.True(await IsLineDone(noteId));
        await app.SetTask(taskId, "setdone", "isDone", "false");

        _ = await Post("unlinknote", taskId, noteId);
        Assert.True(await IsInList());
        _ = await Post("linknote", taskId, noteId);
        Assert.False(await IsInList());
    }

    [Fact]
    public async Task Lines_come_back_with_their_project()
    {
        var projectId = await app.AddProject(NewName());
        var (noteId, taskId) = await app.AddLinkedLine(NewName("line"), projectId);
        await app.SetTask(taskId, "setdone", "isDone", "true");
        _ = await app.Client.Post("/projects/delete", new() { ["id"] = projectId });
        _ = await app.SaveNote(noteId, "Linked", (await app.GetNote<string>(noteId, "body"))!.Replace("checked", ""));

        _ = await app.Client.Post("/trash/RestoreProject", new() { ["id"] = projectId });

        Assert.True(await IsLineDone(noteId));
    }

    [Fact]
    public async Task A_note_in_the_trash_keeps_up_with_its_task()
    {
        var (noteId, taskId) = await app.AddLinkedLine(NewName("line"));
        _ = await app.TrashNote(noteId);
        Assert.DoesNotContain(noteId, await GetList($"/projects/tasks/{taskId}"));

        await app.SetTask(taskId, "setdone", "isDone", "true");
        _ = await app.Client.Post("/trash/Restore", new() { ["noteId"] = noteId });

        Assert.True(await IsLineDone(noteId));
        Assert.Contains(noteId, await GetList($"/projects/tasks/{taskId}"));

        _ = await app.TrashNote(noteId);
        _ = await app.Client.Post("/trash/DeleteForever", new() { ["noteId"] = noteId });
        await app.SetTask(taskId, "setdone", "isDone", "false");
        _ = await GetList($"/projects/tasks/{taskId}");
    }

    [Fact]
    public async Task Find_and_link_a_note()
    {
        var word = NewName("w").Replace(" ", "");
        var first = await app.AddNote($"{word} first");
        var second = await app.AddNote($"{word} second");
        var id = await app.AddTask(NewName());
        // Like the tasks from before they could have notes
        await app.Database.Execute("update project_tasks set note_ids = null where id = $1", id);
        _ = await GetList("/tasks");
        await app.SetTask(id, "setdone", "isDone", "false");
        await app.Database.Execute("update project_tasks set note_ids = null where id = $1", id);
        Task<string> Find(string q) => app.Client.GetPage($"/projects/tasks/{id}/notes?q={q}");

        Assert.Contains(first, await Find(word));
        Assert.Contains(second, await Find("")); // The recent ones

        _ = await Post("linknote", id, first);
        _ = await Post("linknote", id, first);
        Assert.Equal(1, await app.Database.Get<int>("select cardinality(note_ids) from project_tasks where id = $1", id));
        Assert.DoesNotContain(first, await Find(word));
        Assert.Contains("No notes found", await Find("nothing-like-this"));

        using var gone = await Post("linknote", id, "nope");
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
        using var noTask = await Post("linknote", "nope", first);
        Assert.Equal(HttpStatusCode.NotFound, noTask.StatusCode);
    }
}
