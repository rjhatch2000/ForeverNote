using ForeverNote.Tests.Infrastructure;
using System.Net;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

public class NoteRecordingsTests(App app)
{
    private Task<long> Count(string noteId) => app.Database.Get<long>("select count(*) from note_recordings where note_id = $1", noteId);

    [Fact]
    public async Task Add_rename_and_remove()
    {
        var id = await app.AddNote(NewName());
        var content = CreateRecording();
        var recordingId = await app.AddRecording(id, "First", content, duration: 3725);
        var url = $"/notes/recordings/{id}/{recordingId}";

        using var recording = await app.Client.Get(url);
        Assert.Equal("audio/webm", recording.Content.Headers.ContentType?.MediaType);
        Assert.Equal(content, await recording.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.Contains("1:02:05", await app.Client.GetPage($"/notes/note/{id}"));

        using var renamed = await app.Client.Post($"{url}/update", new() { ["title"] = " A <b>title</b> " });
        Assert.Equal(HttpStatusCode.NoContent, renamed.StatusCode);
        Assert.Contains("value=\"A &lt;b&gt;title&lt;/b&gt;\"", await app.Client.GetPage($"/notes/note/{id}"));

        using var removed = await app.Client.Post($"{url}/remove", []);
        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
        using var gone = await app.Client.Get(url);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [Fact]
    public async Task A_browser_can_ask_for_a_part()
    {
        var id = await app.AddNote(NewName());
        var content = CreateRecording();
        var recordingId = await app.AddRecording(id, "Parts", content);

        using var part = await app.Client.GetPart($"/notes/recordings/{id}/{recordingId}", 100, 199);

        Assert.Equal(HttpStatusCode.PartialContent, part.StatusCode);
        Assert.Equal(content[100..200], await part.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Other_files_are_refused()
    {
        var id = await app.AddNote(NewName());

        foreach (var content in new[] { "<script>alert(1)</script>"u8.ToArray(), [], CreateImage(10, 10) })
        {
            using var response = await app.Client.PostFile($"/notes/recordings/{id}", "file", content, "a.webm");
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
        Assert.Equal(0, await Count(id));
    }

    [Fact]
    public async Task A_recording_is_only_for_its_own_note_and_after_signing_in()
    {
        var id = await app.AddNote(NewName());
        var other = await app.AddNote(NewName());
        var recordingId = await app.AddRecording(id, "Mine");

        using var wrongNote = await app.Client.Get($"/notes/recordings/{other}/{recordingId}");
        Assert.Equal(HttpStatusCode.NotFound, wrongNote.StatusCode);
        using var wrongRemove = await app.Client.Post($"/notes/recordings/{other}/{recordingId}/remove", []);
        using var wrongRename = await app.Client.Post($"/notes/recordings/{other}/{recordingId}/update", new() { ["title"] = "x" });
        Assert.Equal(HttpStatusCode.NotFound, wrongRename.StatusCode);
        Assert.Equal(1, await Count(id));
        using var visitor = app.CreateClient();
        using var signedOut = await visitor.Get($"/notes/recordings/{id}/{recordingId}");
        Assert.Equal(HttpStatusCode.Redirect, signedOut.StatusCode);
    }

    [Fact]
    public async Task In_the_trash_it_can_be_played_and_after_that_it_is_gone()
    {
        var id = await app.AddNote(NewName());
        var recordingId = await app.AddRecording(id, "Old call");
        _ = await app.TrashNote(id);

        var page = await app.Client.GetPage($"/trash/{id}");
        Assert.Contains($"/notes/recordings/{id}/{recordingId}", page);
        Assert.DoesNotContain("recording-remove", page);
        using var change = await app.Client.Post($"/notes/recordings/{id}/{recordingId}/remove", []);
        Assert.Equal(HttpStatusCode.NotFound, change.StatusCode);

        _ = await app.Client.Post("/trash/DeleteForever", new() { ["noteId"] = id });
        Assert.Null(await app.GetNote<string>(id, "id"));
        Assert.Equal(0, await Count(id));
    }
}
