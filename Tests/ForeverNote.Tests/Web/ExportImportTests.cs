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
        var export = await response.Content.ReadAsByteArrayAsync();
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

    [Fact]
    public async Task Other_files_are_refused()
    {
        static byte[] Zip(string name, string content)
        {
            using var stream = new MemoryStream();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
            using (var entry = zip.CreateEntry(name).Open())
                entry.Write(Encoding.UTF8.GetBytes(content));
            return stream.ToArray();
        }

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
