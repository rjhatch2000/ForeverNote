using ForeverNote.Tests.Infrastructure;
using System.IO.Compression;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// Where the images, recordings and files of the notes are. Has its own app, because it is a setting for all of them.
/// The tests of one class run one after another, in any order. Each starts and ends with the folder in App_Data.
/// </summary>
public class StorageTests(OwnApp app) : IClassFixture<OwnApp>, IAsyncLifetime
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ForeverNote.Tests", Path.GetRandomFileName());

    private string Default => app.GetFilesFolder();
    private string Other => Path.Combine(_folder, app.Database.Name + "_files");

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        _ = await Save(false, "");
        _ = await Move();
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    private async Task<string> Save(bool inDatabase, string folder)
    {
        _ = await app.Client.Post("/settings/storage", new() { ["inDatabase"] = inDatabase ? "true" : "false", ["folder"] = folder });
        return await app.Client.GetPage("/settings");
    }

    private async Task<string> Move()
    {
        _ = await app.Client.Post("/settings/storage/move", []);
        return await app.Client.GetPage("/settings");
    }

    /// <summary>A note with one of each kind, in a notebook with a picture</summary>
    private async Task<(string NoteId, string NotebookId, Dictionary<string, byte[]> Contents)> AddAll()
    {
        var name = NewName();
        var notebook = await app.AddNotebook(name);
        _ = await app.Client.PostFile("/Notebooks/EditNotebook", "Picture", CreateImage(40, 40), "n.png", new() { ["NotebookId"] = notebook, ["Name"] = name });
        var id = await app.AddNote(NewName(), notebookId: notebook);
        _ = await app.Client.PostFile($"/notes/images/{id}", "file", CreateImage(30, 20), "a.png");
        var recording = await app.AddRecording(id, NewName());
        var file = await app.AddFile(id, "a.zip", [1, 2, 3]);
        var image = await app.Database.Get<string>("select id from pictures where object_id = $1", id);

        var contents = new Dictionary<string, byte[]>();
        foreach (var url in new[] { $"/notes/images/{id}/{image}", $"/notes/recordings/{id}/{recording}", $"/notes/files/{id}/{file}" })
            contents.Add(url, await Get(url));
        var picture = await app.GetNotebook<string>(notebook, "picture_id");
        contents.Add($"/notebooks/picture/{notebook}/{picture}", await Get($"/notebooks/picture/{notebook}/{picture}"));
        Assert.Equal(CreateImage(30, 20), contents.First().Value);
        Assert.Equal([1, 2, 3], contents[$"/notes/files/{id}/{file}"]);
        return (id, notebook, contents);
    }

    private async Task<byte[]> Get(string url)
    {
        using var response = await app.Client.Get(url);
        Assert.True(response.IsSuccessStatusCode, url);
        return await response.Content.ReadAsByteArrayAsync();
    }

    private async Task AssertSame(Dictionary<string, byte[]> contents)
    {
        foreach (var (url, content) in contents)
            Assert.Equal(content, await Get(url));
    }

    private Task<long> CountInDatabase() => app.Database.Get<long>("""
        select (select count(*) from note_files where content is not null) + (select count(*) from note_recordings where content is not null)
            + (select count(*) from pictures where length(picture_binary) > 0)
        """);

    private static string[] Ids(Dictionary<string, byte[]> contents) => contents.Keys.Select(x => x.Split('/').Last()).ToArray();

    private static bool AreIn(string folder, IEnumerable<string> ids) => ids.All(x => File.Exists(Path.Combine(folder, x)));

    [Fact]
    public async Task They_are_in_the_folder_and_not_in_the_database()
    {
        var (id, _, contents) = await AddAll();

        Assert.True(AreIn(Default, Ids(contents)));
        Assert.Equal(0, await CountInDatabase());
        // Nothing of the folder is on the website itself
        foreach (var url in new[] { "/App_Data/Files/", "/Files/" })
        {
            using var response = await app.Client.Get(url + Ids(contents)[0]);
            Assert.False(response.IsSuccessStatusCode);
        }

        // It stays for the backups, but can't be opened anymore
        _ = await app.TrashNote(id);
        await AssertSame(contents);
        _ = await app.Client.Post("/trash/DeleteForever", new() { ["noteId"] = id });
        _ = contents.Remove(contents.Keys.Last());
        Assert.True(AreIn(Path.Combine(Default, "Deleted"), Ids(contents)));
        Assert.False(File.Exists(Path.Combine(Default, Ids(contents)[0])));
        foreach (var url in contents.Keys)
        {
            using var response = await app.Client.Get(url);
            Assert.Equal(System.Net.HttpStatusCode.NotFound, response.StatusCode);
        }
    }

    [Fact]
    public async Task They_can_be_moved_to_another_folder_and_the_database_and_back()
    {
        var (_, _, contents) = await AddAll();
        var (_, _, more) = await AddAll();

        // New ones go to the other folder; the older ones still work where they are
        Assert.Contains("/storage/move\"", await Save(false, _folder));
        var (_, _, newer) = await AddAll();
        Assert.True(AreIn(Other, Ids(newer)));
        Assert.True(AreIn(Default, Ids(contents)));
        await AssertSame(contents);

        Assert.DoesNotContain("/storage/move\"", await Move());
        Assert.True(AreIn(Other, [.. Ids(contents), .. Ids(more), .. Ids(newer)]));
        Assert.False(Directory.Exists(Default));
        await AssertSame(contents);

        // To the database
        _ = await Save(true, _folder);
        await AssertSame(contents);
        Assert.DoesNotContain("/storage/move\"", await Move());
        Assert.Empty(Directory.GetFiles(Other));
        // At least three notes with three of them, and the pictures of three notebooks
        Assert.True(await CountInDatabase() >= 12);
        // The backups of before the move only have the list
        Assert.True(AreIn(Path.Combine(Other, "Deleted"), Ids(contents)));
        Directory.Delete(_folder, recursive: true);
        _ = Directory.CreateDirectory(_folder);
        await AssertSame(contents);
        await AssertSame(newer);

        // And back
        _ = await Save(false, "");
        await AssertSame(more);
        Assert.DoesNotContain("/storage/move\"", await Move());
        Assert.Equal(0, await CountInDatabase());
        Assert.True(AreIn(Default, [.. Ids(contents), .. Ids(more), .. Ids(newer)]));
        await AssertSame(contents);
        await AssertSame(more);
        await AssertSame(newer);
    }

    [Fact]
    public async Task Without_the_drive_nothing_is_lost()
    {
        _ = await Save(false, _folder);
        var (_, _, before) = await AddAll();
        var away = _folder + "-away";
        Directory.Move(_folder, away);
        try
        {
            // New ones go to the database for now
            var (_, _, during) = await AddAll();
            Assert.False(Directory.Exists(_folder));
            var page = await app.Client.GetPage("/settings");
            Assert.Contains("Is its drive connected?", page);
            Assert.Contains("can't be found", System.Net.WebUtility.HtmlDecode(page));
            using var missing = await app.Client.Get(before.Keys.First());
            Assert.Equal(System.Net.HttpStatusCode.NotFound, missing.StatusCode);
            Assert.Contains("Not everything was moved", await Move());
            await AssertSame(during);

            // The old folder isn't forgotten
            _ = await Save(false, "");
            Assert.Contains("Not everything was moved", await Move());
            await AssertSame(during);
        }
        finally
        {
            Directory.Move(away, _folder);
        }

        await AssertSame(before);
        Assert.Contains("were moved", await Move());
        Assert.True(AreIn(Default, Ids(before)));
        await AssertSame(before);
    }

    [Fact]
    public async Task The_folder_has_to_be_outside_of_the_app()
    {
        foreach (var folder in new[] { "Files", app.Folder, Path.Combine(app.Folder, "wwwroot", "files") })
            Assert.Contains("Not saved.", await Save(false, folder));
        Assert.False(Directory.Exists(Path.Combine(app.Folder, "wwwroot", "files")));

        // Two copies in one folder are one copy
        _ = await app.Client.Post("/scheduletasks/secondfolder", new() { ["folder"] = _folder });
        Assert.Contains("second backup folder", await Save(false, _folder));
        _ = await app.Client.Post("/scheduletasks/secondfolder", new() { ["folder"] = "" });
        _ = await Save(false, _folder);
        _ = await app.Client.Post("/scheduletasks/secondfolder", new() { ["folder"] = _folder });
        Assert.Contains("Not saved.", await app.Client.GetPage("/scheduletasks"));
    }

    [Fact]
    public async Task An_import_that_fails_leaves_no_files()
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Write(string name, string text)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name, CompressionLevel.NoCompression).Open());
                writer.Write(text);
            }
            Write("notes.json", """
                {"Format":"ForeverNote","Version":1,"Notebooks":[],"Notes":[{"Id":"000000000000000000000001","Title":"Import","Files":[{"File":"good.txt","Name":"good.txt"},{"File":"bad.txt","Name":"bad.txt"}]}]}
                """);
            Write("good.txt", "the good one");
            Write("bad.txt", "the bad one");
        }
        var content = stream.ToArray();
        var before = Directory.Exists(Default) ? Directory.GetFiles(Default) : [];

        // Its checksum is wrong now
        content[content.AsSpan().IndexOf("the bad one"u8)]++;
        using var response = await app.Client.PostFile("/notes/import", "file", content, "export.zip");

        Assert.Contains("Nothing was imported", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(before, Directory.Exists(Default) ? Directory.GetFiles(Default) : []);
        Assert.Null(await app.GetNote<string>("000000000000000000000001", "id"));
    }
}
