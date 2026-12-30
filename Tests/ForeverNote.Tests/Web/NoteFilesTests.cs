using ForeverNote.Tests.Infrastructure;
using System.Net;
using System.Security.Cryptography;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

public class NoteFilesTests(App app)
{
    private Task<long> Count(string noteId) => app.Database.Get<long>("select count(*) from note_files where note_id = $1", noteId);

    [Theory]
    [InlineData("report.pdf", "application/pdf")]
    [InlineData("notes.TXT", "text/plain")]
    [InlineData("song.mp3", "audio/mpeg")]
    [InlineData("clip.mp4", "video/mp4")]
    [InlineData("phone.mov", "video/mp4")]
    // These could run a script as a part of the app
    [InlineData("page.html", null)]
    [InlineData("drawing.svg", null)]
    [InlineData("feed.xml", null)]
    [InlineData("archive.zip", null)]
    [InlineData("tool.exe", null)]
    [InlineData("no extension", null)]
    public async Task Any_type_can_be_downloaded_and_only_safe_ones_open(string name, string? openAs)
    {
        var id = await app.AddNote(NewName());
        var content = RandomNumberGenerator.GetBytes(3000);
        var url = $"/notes/files/{id}/{await app.AddFile(id, name, content)}";

        using var download = await app.Client.Get(url);
        Assert.Equal(content, await download.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.Equal("application/octet-stream", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal(name, download.Content.Headers.ContentDisposition?.FileNameStar);

        using var open = await app.Client.Get(url + "?open=true");
        Assert.Equal(openAs ?? "application/octet-stream", open.Content.Headers.ContentType?.MediaType);
        Assert.Equal(openAs == null ? "attachment" : "inline", open.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("nosniff", string.Join("", open.Headers.GetValues("X-Content-Type-Options")));

        using var part = await app.Client.GetPart(url, 100, 199);
        Assert.Equal(HttpStatusCode.PartialContent, part.StatusCode);
        Assert.Equal(content[100..200], await part.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_name_can_be_anything()
    {
        var id = await app.AddNote(NewName());
        _ = await app.AddFile(id, "C:\\folder\\<b>a & b</b>.txt", [1]);
        Assert.Equal("b>.txt", await app.Database.Get<string>("select name from note_files where note_id = $1", id));

        var other = await app.AddNote(NewName());
        _ = await app.AddFile(other, "<i>" + new string('x', 300) + ".pdf", [1]);
        var name = (await app.Database.Get<string>("select name from note_files where note_id = $1", other))!;
        Assert.Equal(200, name.Length);
        Assert.EndsWith("x.pdf", name);
        Assert.DoesNotContain("<i>xx", await app.Client.GetPage($"/notes/note/{other}"));
    }

    [Fact]
    public async Task A_large_file_fits_and_an_empty_one_is_refused()
    {
        var id = await app.AddNote(NewName());
        var content = RandomNumberGenerator.GetBytes(100 * 1024 * 1024);

        var fileId = await app.AddFile(id, "video.mp4", content);
        using var download = await app.Client.Get($"/notes/files/{id}/{fileId}");
        var downloaded = await download.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
        Assert.True(content.AsSpan().SequenceEqual(downloaded));

        using var tooLarge = await app.Client.PostFile($"/notes/files/{id}", "file", [.. content, 1], "larger.mp4");
        Assert.Equal(HttpStatusCode.BadRequest, tooLarge.StatusCode);
        using var empty = await app.Client.PostFile($"/notes/files/{id}", "file", [], "empty.txt");
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(1, await Count(id));
    }

    [Fact]
    public async Task A_file_is_only_for_its_own_note_and_after_signing_in()
    {
        var id = await app.AddNote(NewName());
        var other = await app.AddNote(NewName());
        var fileId = await app.AddFile(id, "mine.pdf", [1, 2, 3]);

        using var wrongNote = await app.Client.Get($"/notes/files/{other}/{fileId}");
        Assert.Equal(HttpStatusCode.NotFound, wrongNote.StatusCode);
        using var wrongRemove = await app.Client.Post($"/notes/files/{other}/{fileId}/remove", []);
        Assert.Equal(1, await Count(id));
        using var visitor = app.CreateClient();
        using var signedOut = await visitor.Get($"/notes/files/{id}/{fileId}");
        Assert.Equal(HttpStatusCode.Redirect, signedOut.StatusCode);

        using var removed = await app.Client.Post($"/notes/files/{id}/{fileId}/remove", []);
        Assert.Equal(0, await Count(id));
    }

    [Fact]
    public async Task In_the_trash_it_can_be_downloaded_and_after_that_it_is_gone()
    {
        var id = await app.AddNote(NewName());
        var fileId = await app.AddFile(id, "old.zip", [1, 2, 3]);
        _ = await app.TrashNote(id);

        var page = await app.Client.GetPage($"/trash/{id}");
        Assert.Contains($"/notes/files/{id}/{fileId}", page);
        Assert.DoesNotContain("file-remove", page);
        using var change = await app.Client.PostFile($"/notes/files/{id}", "file", [1], "new.txt");
        Assert.Equal(HttpStatusCode.NotFound, change.StatusCode);

        _ = await app.Client.Post("/trash/DeleteForever", new() { ["noteId"] = id });
        Assert.Null(await app.GetNote<string>(id, "id"));
        Assert.Equal(0, await Count(id));
    }

    [Fact]
    public async Task Search_finds_recordings_and_files()
    {
        var word = NewName("q").Replace(" ", "");
        var title = NewName("Attachments");
        var id = await app.AddNote(title, "about tea");
        _ = await app.AddRecording(id, $"Call {word} <b>");
        _ = await app.AddRecording(id, "Something else");
        _ = await app.AddFile(id, $"Invoice-{word}.pdf", [1]);
        var trashed = await app.AddNote(NewName("Trashed"));
        _ = await app.AddRecording(trashed, word);
        _ = await app.TrashNote(trashed);

        var page = await app.Client.GetPage($"/search?q={word.ToUpperInvariant()}");
        Assert.Contains("1 note found", page);
        Assert.Contains($"Call <mark class=\"p-0\">{word}</mark> &lt;b&gt;", page);
        Assert.Contains($"Invoice-<mark class=\"p-0\">{word}</mark>.pdf", page);
        Assert.DoesNotContain("Something else", page);
        // Every word somewhere: in the text, a recording and a file
        Assert.Contains(title, await app.Client.GetPage($"/search?q=tea+call+invoice-{word}"));
        Assert.Contains("0 notes found", await app.Client.GetPage($"/search?q=coffee+{word}"));
    }
}
