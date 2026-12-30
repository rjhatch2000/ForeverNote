using SkiaSharp;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace ForeverNote.Tests.Infrastructure;

/// <summary>
/// The things that many tests start with
/// </summary>
public static class AppExtensions
{
    private static readonly SemaphoreSlim _keyLock = new(1, 1);
    private static readonly SemaphoreSlim _invitationLock = new(1, 1);

    /// <summary>A name that no other test uses</summary>
    public static string NewName(string start = "Test") => $"{start} {Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(5))}";

    /// <summary>Another user, invited by the administrator and signed in</summary>
    public static async Task<Client> AddUser(this App app, string email, string password = "password-of-another")
    {
        string link;
        // Two at once would get each other's link
        await _invitationLock.WaitAsync();
        try
        {
            using var invited = await app.Client.Post("/settings/invitations", new() { ["email"] = email });
            Assert.Equal(HttpStatusCode.Redirect, invited.StatusCode);
            link = Regex.Match(await app.Client.GetPage("/settings/invitations"), "id=\"invitation-link\"[^>]*value=\"[^\"]*(/invitation/[^\"]*)\"").Groups[1].Value;
        }
        finally
        {
            _ = _invitationLock.Release();
        }
        // Not used after this: its token is of before signing in
        using (var visitor = app.CreateClient())
        using (var response = await visitor.Post(link, new() { ["Password"] = password, ["ConfirmPassword"] = password }, tokenPage: link))
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var client = app.CreateClient();
        Assert.True(await client.SignIn(email, password), "The new user can't sign in.");
        return client;
    }

    public static async Task<string> AddNotebook(this App app, string name, string parentId = "", string description = "")
    {
        var response = await app.Client.Post("/Notebooks/CreateNotebook",
            new() { ["Title"] = name, ["Description"] = description, ["SelectedParentNotebookId"] = parentId }, referrer: "/notebooks");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return (await app.Database.Get<string>("select id from notebooks where name = $1", name))!;
    }

    /// <param name="fields">Like the fields of the form</param>
    public static async Task<string> AddProject(this App app, string name, Dictionary<string, string>? fields = null)
    {
        using var response = await app.Client.Post("/projects/save", new(fields ?? []) { ["name"] = name }, referrer: "/projects/new");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!.ToString().Split('/', '#')[2];
    }

    /// <returns>The id of the task</returns>
    public static async Task<string> AddTask(this App app, string title, string projectId = "", string priority = "", string effort = "")
    {
        using var response = await app.Client.Post("/projects/tasks/add",
            new() { ["titles"] = title, ["projectId"] = projectId, ["priority"] = priority, ["effort"] = effort }, referrer: "/tasks");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return (await app.Database.Get<string>("select id from project_tasks where title = $1", title))!;
    }

    /// <summary>Makes tasks of lines of a note</summary>
    /// <returns>Their ids, in the order of the lines</returns>
    public static async Task<string[]> AddTasksFromNote(this App app, string noteId, string titles, string projectId = "", string dueOn = "")
    {
        using var response = await app.Client.Post("/projects/tasks/fromnote", new() { ["noteId"] = noteId, ["titles"] = titles, ["projectId"] = projectId, ["dueOn"] = dueOn });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return Regex.Match(await response.Content.ReadAsStringAsync(), "data-new-task-ids=\"([^\"]*)\"").Groups[1].Value.Split(' ');
    }

    /// <summary>A note with a checklist line that became a task</summary>
    public static async Task<(string NoteId, string TaskId)> AddLinkedLine(this App app, string line, string projectId = "")
    {
        var noteId = await app.AddNote(NewName());
        var taskId = (await app.AddTasksFromNote(noteId, line, projectId))[0];
        _ = await app.SaveNote(noteId, "Linked", $"<ul class=\"checklist\"><li data-task=\"{taskId}\">{line}</li><li>other</li></ul>");
        return (noteId, taskId);
    }

    public static async Task SetTask(this App app, string id, string action, string field, string value)
    {
        using var response = await app.Client.Post($"/projects/tasks/{action}", new() { ["id"] = id, [field] = value }, referrer: "/tasks");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public static async Task<string> AddNote(this App app, string title, string body = "", string notebookId = "", string tags = "")
    {
        var response = await app.Client.Post("/Notes/CreateNoteFromModal",
            new() { ["Title"] = title, ["Body"] = body, ["SelectedNotebookId"] = notebookId, ["Tags"] = tags });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!.ToString().Split('/').Last();
    }

    /// <summary>Notes with numbers in their titles, which were changed one after the other: the last one is the first in a list</summary>
    /// <returns>Their ids, in the order of their titles</returns>
    public static async Task<List<string>> AddNotes(this App app, int count, string title, string notebookId = "", string tags = "")
    {
        var ids = new List<string>();
        for (var i = 1; i <= count; i++)
            ids.Add(await app.AddNote($"{title} {i:00}", notebookId: notebookId, tags: tags));
        return ids;
    }

    /// <summary>A note with a formatted text, like the editor stores it</summary>
    public static async Task<string> AddHtmlNote(this App app, string title, string html, string notebookId = "")
    {
        var id = await app.AddNote(title, notebookId: notebookId);
        _ = await app.SaveNote(id, title, html, notebookId);
        return id;
    }

    public static Task<HttpResponseMessage> SaveNote(this App app, string id, string title, string html, string notebookId = "", string? referrer = null)
    {
        return app.Client.Post("/Notes/Save", new()
        {
            ["Note.Id"] = id,
            ["Note.Title"] = title,
            ["Note.Body"] = html,
            ["Note.BodyIsHtml"] = "true",
            ["Note.NotebookId"] = notebookId,
        }, referrer ?? $"/notes/note/{id}");
    }

    public static Task<HttpResponseMessage> TrashNote(this App app, string id)
    {
        return app.Client.Post("/Notes/Delete", new() { ["Note.Id"] = id }, $"/notes/note/{id}");
    }

    /// <summary>Not a real one, but it starts like the ones of Edge</summary>
    public static byte[] CreateRecording(int length = 1000) => [0x1A, 0x45, 0xDF, 0xA3, .. RandomNumberGenerator.GetBytes(length)];

    /// <returns>The id of the recording</returns>
    public static async Task<string> AddRecording(this App app, string noteId, string title, byte[]? content = null, int duration = 65)
    {
        using var response = await app.Client.PostFile($"/notes/recordings/{noteId}", "file", content ?? CreateRecording(), "recording",
            new() { ["title"] = title, ["duration"] = $"{duration}" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await app.Database.Get<string>("select id from note_recordings where note_id = $1 and title = $2", noteId, title))!;
    }

    /// <returns>The id of the file</returns>
    public static async Task<string> AddFile(this App app, string noteId, string name, byte[] content)
    {
        using var response = await app.Client.PostFile($"/notes/files/{noteId}", "file", content, name);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await app.Database.Get<string>("select id from note_files where note_id = $1 order by created_on_utc desc limit 1", noteId))!;
    }

    /// <param name="time">On the clock of UTC, unless there is a time zone</param>
    /// <param name="delivery">See NoteAlertDelivery</param>
    /// <returns>The id of the alert</returns>
    public static async Task<string> AddAlert(this App app, string noteId, DateTime time, string message = "", string repeat = "", int delivery = 0, string timeZone = "UTC")
    {
        // The form has whole seconds. Without the rest of this one, an alert that is almost there would be over already.
        var wholeSeconds = new DateTime(time.Ticks - time.Ticks % TimeSpan.TicksPerSecond, time.Kind);
        if (timeZone == "UTC" && time > DateTime.UtcNow && wholeSeconds < DateTime.UtcNow.AddMilliseconds(300))
            time = wholeSeconds.AddSeconds(1);

        using var response = await app.Client.Post("/alerts/save", new()
        {
            ["noteId"] = noteId, ["time"] = time.ToString("yyyy-MM-ddTHH:mm:ss"), ["timeZone"] = timeZone, ["message"] = message, ["repeat"] = repeat, ["delivery"] = $"{delivery}",
        });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await app.Database.Get<string>("select id from note_alerts where note_id = $1 order by created_on_utc desc limit 1", noteId))!;
    }

    /// <summary>The folder that the files of the notes are in, if the settings don't say something else</summary>
    public static string GetFilesFolder(this App app) => Path.Combine(app.Folder, "App_Data", "Files");

    /// <summary>A WAV file with a tone, which every browser can play</summary>
    public static byte[] CreateSound(int seconds = 2)
    {
        const int RATE = 8000;
        var length = RATE * seconds;
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8);
        writer.Write(36 + length);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(RATE);
        writer.Write(RATE);
        writer.Write((short)1);
        writer.Write((short)8);
        writer.Write("data"u8);
        writer.Write(length);
        for (var i = 0; i < length; i++)
            writer.Write((byte)(128 + 60 * Math.Sin(i * 2 * Math.PI * 440 / RATE)));
        return stream.ToArray();
    }

    /// <returns>The key, which is only shown once</returns>
    public static async Task<string> AddKey(this App app, string name, bool hasFullAccess = false, bool canSeeAlerts = false)
    {
        // Two at once would get each other's key
        await _keyLock.WaitAsync();
        try
        {
            _ = await app.Client.Post("/settings/api-keys", new() { ["Name"] = name, ["HasFullAccess"] = hasFullAccess ? "true" : "false", ["CanSeeAlerts"] = canSeeAlerts ? "true" : "false" });
            var match = Regex.Match(await app.Client.GetPage("/settings/api-keys"), "value=\"(fn_[A-Za-z0-9]{43})\"");
            Assert.True(match.Success, "The new key isn't shown.");
            return match.Groups[1].Value;
        }
        finally
        {
            _ = _keyLock.Release();
        }
    }

    /// <summary>One column of a note</summary>
    public static Task<T?> GetNote<T>(this App app, string id, string column)
    {
        return app.Database.Get<T>($"select {column} from notes where id = $1", id);
    }

    /// <summary>One column of a notebook</summary>
    public static Task<T?> GetNotebook<T>(this App app, string id, string column)
    {
        return app.Database.Get<T>($"select {column} from notebooks where id = $1", id);
    }

    /// <summary>For something that the page does without showing it</summary>
    public static async Task WaitFor(Func<Task<bool>> condition, int seconds = 5)
    {
        for (var i = 0; i < seconds * 10; i++)
        {
            if (await condition())
                return;
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
        Assert.Fail($"It didn't happen within {seconds} seconds.");
    }

    /// <summary>The left half is red, the right half is blue</summary>
    public static byte[] CreateImage(int width, int height, SKEncodedImageFormat format = SKEncodedImageFormat.Png)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        using (var red = new SKPaint { Color = SKColors.Red })
        {
            canvas.Clear(SKColors.Blue);
            canvas.DrawRect(0, 0, width / 2, height, red);
        }
        using var data = bitmap.Encode(format, 95);
        return data.ToArray();
    }
}
