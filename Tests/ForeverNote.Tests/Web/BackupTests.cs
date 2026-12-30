using ForeverNote.Tests.Infrastructure;
using System.Diagnostics;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// Has its own app, so its folder only has the backups of these tests. They need the container of docker-compose.yml.
/// The tests of one class run one after another, in any order.
/// </summary>
public class BackupTests(OwnAppWithTasks app) : IClassFixture<OwnAppWithTasks>, IAsyncLifetime
{
    private const string BACKUP = "BackupDatabase";
    private const string COPY = "CopyBackups";

    private string Folder => Path.Combine(app.Folder, "App_Data", "Backups");
    // Outside of the app
    private readonly string _secondFolder = Path.Combine(Path.GetTempPath(), "ForeverNote.Tests", Path.GetRandomFileName());

    // The app makes the first one by itself
    public async ValueTask InitializeAsync()
    {
        await WaitFor(() => app.Database.Get<bool>(
            "select count(*) = 2 from schedule_tasks where (type like '%BackupDatabase%' or type like '%CopyBackups%') and last_start_utc is not null and (last_success_utc is not null or last_non_success_end_utc is not null)"), seconds: 30);
    }

    public async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        _ = await SetSecondFolder("");
        if (Directory.Exists(_secondFolder))
            Directory.Delete(_secondFolder, recursive: true);
    }

    private static string[] GetNames(string folder) => Directory.GetFiles(folder).Select(x => Path.GetFileName(x)).Order(StringComparer.Ordinal).ToArray();

    private async Task Run(string task)
    {
        // The time in the name of a backup is in seconds
        await Task.Delay(1100, TestContext.Current.CancellationToken);
        var id = await app.Database.Get<string>("select id from schedule_tasks where type like '%' || $1 || '%'", task);
        _ = await app.Client.Post("/scheduletasks/run", new() { ["taskId"] = id! });
    }

    private Task<string?> GetError(string task) => app.Database.Get<string>("select last_error from schedule_tasks where type like '%' || $1 || '%'", task);

    private async Task<string> SetSecondFolder(string folder)
    {
        _ = await app.Client.Post("/scheduletasks/secondfolder", new() { ["folder"] = folder });
        return await app.Client.GetPage("/scheduletasks");
    }

    [Fact]
    public async Task Backups_are_made_after_the_start_and_when_asked()
    {
        var before = GetNames(Folder);
        Assert.NotEmpty(before);

        await Run(BACKUP);

        var name = Assert.Single(GetNames(Folder).Except(before));
        Assert.Matches($@"^{app.Database.Name}_\d{{4}}-\d\d-\d\d_\d{{6}}\.dump$", name);
        // A dump of pg_dump starts with this
        Assert.Equal("PGDMP"u8.ToArray(), (await File.ReadAllBytesAsync(Path.Combine(Folder, name), TestContext.Current.CancellationToken))[..5]);
        Assert.DoesNotContain("failing-task", await app.Client.GetPage("/"));
    }

    [Fact]
    public async Task The_newest_30_are_kept_and_other_files_too()
    {
        foreach (var file in Directory.GetFiles(Folder))
            File.Delete(file);
        for (var day = 1; day <= 31; day++)
            await File.WriteAllTextAsync(Path.Combine(Folder, $"{app.Database.Name}_2020-01-{day:00}_000000.dump"), "old", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(Folder, "other_2020-01-01_000000.dump"), "other", TestContext.Current.CancellationToken);

        await Run(BACKUP);

        var names = GetNames(Folder);
        Assert.Contains("other_2020-01-01_000000.dump", names);
        var own = names.Where(x => x.StartsWith(app.Database.Name)).ToList();
        Assert.Equal(30, own.Count);
        // The new one, and the 29 before it
        Assert.EndsWith("_2020-01-03_000000.dump", own[0]);
        Assert.DoesNotContain("_2020-", own[^1]);

        foreach (var file in Directory.GetFiles(Folder, "*_2020-*"))
            File.Delete(file);
    }

    [Fact]
    public async Task The_second_folder_gets_every_backup_also_after_its_drive_was_away()
    {
        Assert.Contains(WebEncode(_secondFolder), await SetSecondFolder($"\"{_secondFolder}\""));
        Assert.Equal(GetNames(Folder), GetNames(_secondFolder));

        await Run(BACKUP);
        Assert.Equal(GetNames(Folder), GetNames(_secondFolder));

        // Without the drive there still is a backup, and the Home page says that it wasn't copied
        var away = _secondFolder + "-away";
        Directory.Move(_secondFolder, away);
        try
        {
            var count = GetNames(Folder).Length;
            await Run(BACKUP);
            Assert.Equal(count + 1, GetNames(Folder).Length);
            Assert.True(string.IsNullOrEmpty(await GetError(BACKUP)));
            await Run(COPY);
            Assert.Contains("can't be found", await GetError(COPY));
            Assert.Contains("failing-task", await app.Client.GetPage("/"));
            // Something else can have the letter of the drive now
            Assert.False(Directory.Exists(_secondFolder));
        }
        finally
        {
            Directory.Move(away, _secondFolder);
        }

        // It has a damaged copy, one that stopped halfway, and a file of someone else
        var names = GetNames(Folder);
        await File.WriteAllTextAsync(Path.Combine(_secondFolder, names[0]), "damaged", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(_secondFolder, names[^1] + ".partial"), "half", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(_secondFolder, "~holiday.jpg"), "photo", TestContext.Current.CancellationToken);
        await Run(COPY);
        Assert.Equal([.. names, "~holiday.jpg"], GetNames(_secondFolder));
        Assert.All(names, x => Assert.Equal(File.ReadAllBytes(Path.Combine(Folder, x)), File.ReadAllBytes(Path.Combine(_secondFolder, x))));
        Assert.DoesNotContain("failing-task", await app.Client.GetPage("/"));
    }

    [Fact]
    public async Task The_second_folder_has_to_be_outside_of_the_app()
    {
        foreach (var folder in new[] { "Backups", @"..\Backups", app.Folder, Path.Combine(app.Folder, "wwwroot", "backups") })
            Assert.Contains("is-invalid", await SetSecondFolder(folder));

        Assert.False(Directory.Exists(Path.Combine(app.Folder, "wwwroot", "backups")));
    }

    [Fact]
    public async Task Restore_brings_back_the_notes()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "The script is for Windows.");
        var title = NewName();
        var id = await app.AddNote(title, "in the backup");
        _ = await app.Client.PostFile($"/notes/images/{id}", "file", CreateImage(30, 20), "a.png");
        var file = $"/notes/files/{id}/{await app.AddFile(id, "a.pdf", [7, 8, 9])}";
        await Run(BACKUP);
        var backup = GetNames(Folder)[^1];
        _ = await app.SaveNote(id, title, "<p>changed later</p>");
        // Only the backup knows them now
        _ = await app.TrashNote(id);
        _ = await app.Client.Post("/trash/DeleteForever", new() { ["noteId"] = id });
        var later = await app.AddNote(NewName());

        await app.Stop();
        try
        {
            var count = GetNames(Folder).Length;
            var output = await RunScript("Restore-Database.ps1", backup, "-Force", "-Database", app.Database.Name, "-Folder", Folder);
            Assert.Contains($"Restored {backup}", output);
            // Of what was replaced
            Assert.Equal(count + 1, GetNames(Folder).Length);
        }
        finally
        {
            await app.Database.Reconnect();
            await app.Start();
        }

        Assert.Equal("in the backup", await app.GetNote<string>(id, "body"));
        Assert.Null(await app.GetNote<string>(later, "id"));
        var image = Regex.Match(await app.Client.GetPage($"/notes/note/{id}"), $"/notes/images/{id}/\\w+").Value;
        using var response = await app.Client.Get(image);
        Assert.Equal(CreateImage(30, 20), await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        using var fileResponse = await app.Client.Get(file);
        Assert.Equal([7, 8, 9], await fileResponse.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        await Run(BACKUP);
        Assert.True(File.Exists(Path.Combine(app.GetFilesFolder(), file.Split('/').Last())));
    }

    [Fact]
    public async Task Files_are_copied_once_and_come_back_from_the_copy()
    {
        var id = await app.AddNote(NewName());
        var file = await app.AddFile(id, "a.pdf", [1, 2, 3]);
        var removed = await app.AddFile(id, "b.pdf", [4, 5, 6]);
        _ = await app.Client.Post($"/notes/files/{id}/{removed}/remove", []);
        _ = await SetSecondFolder(_secondFolder);
        var copies = Path.Combine(_secondFolder, app.Database.Name + "_files");
        Assert.Equal([1, 2, 3], File.ReadAllBytes(Path.Combine(copies, file)));
        // A backup of just before that can have it
        Assert.Equal([4, 5, 6], File.ReadAllBytes(Path.Combine(copies, "Deleted", removed)));

        // Not again
        var time = new DateTime(2024, 5, 6, 7, 8, 9, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(Path.Combine(copies, file), time);
        await Run(COPY);
        Assert.Equal(time, File.GetLastWriteTimeUtc(Path.Combine(copies, file)));

        // Another computer, with only the second folder
        Directory.Delete(app.GetFilesFolder(), recursive: true);
        using (var response = await app.Client.Get($"/notes/files/{id}/{file}"))
            Assert.Equal([1, 2, 3], await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        await Run(COPY);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(Path.Combine(app.GetFilesFolder(), file)));

        // A damaged one doesn't replace the good one
        await File.WriteAllTextAsync(Path.Combine(app.GetFilesFolder(), file), "damaged", TestContext.Current.CancellationToken);
        await Run(COPY);
        Assert.Contains("damaged", await GetError(COPY));
        Assert.Equal([1, 2, 3], File.ReadAllBytes(Path.Combine(copies, file)));
        File.Copy(Path.Combine(copies, file), Path.Combine(app.GetFilesFolder(), file), overwrite: true);
        await Run(COPY);
        Assert.True(string.IsNullOrEmpty(await GetError(COPY)));
    }

    [Fact]
    public async Task Deleted_files_stay_for_as_long_as_a_backup_needs_them()
    {
        var id = await app.AddNote(NewName());
        var needed = await app.AddFile(id, "needed.pdf", [1]);
        var expired = await app.AddFile(id, "expired.pdf", [2]);
        var kept = await app.AddFile(id, "kept.pdf", [3]);
        foreach (var x in new[] { needed, expired })
            _ = await app.Client.Post($"/notes/files/{id}/{x}/remove", []);
        _ = await SetSecondFolder(_secondFolder);
        await Run(BACKUP);

        var folders = new[] { app.GetFilesFolder(), Path.Combine(_secondFolder, app.Database.Name + "_files") };
        var oldest = DateTime.UtcNow.AddDays(-10);
        foreach (var backups in new[] { Folder, _secondFolder })
            await File.WriteAllTextAsync(Path.Combine(backups, $"{app.Database.Name}_{oldest.ToLocalTime():yyyy-MM-dd_HHmmss}.dump"), "old", TestContext.Current.CancellationToken);
        // Without a row, from when the app stopped halfway
        var orphan = new string('a', 24);
        foreach (var folder in folders)
        {
            File.SetLastWriteTimeUtc(Path.Combine(folder, "Deleted", needed), oldest.AddDays(1));
            File.SetLastWriteTimeUtc(Path.Combine(folder, "Deleted", expired), oldest.AddDays(-2));
            File.SetLastWriteTimeUtc(Path.Combine(folder, kept), oldest.AddDays(-5));
            await File.WriteAllTextAsync(Path.Combine(folder, orphan), "orphan", TestContext.Current.CancellationToken);
            File.SetLastWriteTimeUtc(Path.Combine(folder, orphan), oldest);
            await File.WriteAllTextAsync(Path.Combine(folder, "holiday.jpg"), "photo", TestContext.Current.CancellationToken);
        }

        await Run(BACKUP);

        foreach (var folder in folders)
        {
            Assert.True(File.Exists(Path.Combine(folder, "Deleted", needed)));
            Assert.False(File.Exists(Path.Combine(folder, "Deleted", expired)));
            Assert.True(File.Exists(Path.Combine(folder, kept)));
            Assert.True(File.Exists(Path.Combine(folder, "Deleted", orphan)));
            Assert.True(File.Exists(Path.Combine(folder, "holiday.jpg")));
            File.Delete(Path.Combine(folder, "holiday.jpg"));
        }
    }

    private static async Task<string> RunScript(string script, params string[] arguments)
    {
        // Without a database the script replaces the real one
        var database = arguments[Array.IndexOf(arguments, "-Database") + 1];
        Assert.StartsWith("forevernote_test_", database);

        var start = new ProcessStartInfo("powershell",
            ["-NoProfile", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(Paths.Repository, "scripts", script), .. arguments])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        using var process = Process.Start(start)!;
        process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        Assert.True(process.ExitCode == 0, await output + await error);
        return await output;
    }

    private static string WebEncode(string text) => System.Net.WebUtility.HtmlEncode(text);
}

public class FailingBackupTests(OwnAppWithBrokenBackups app) : IClassFixture<OwnAppWithBrokenBackups>
{
    [Fact]
    public async Task A_backup_that_fails_is_shown_and_leaves_nothing_behind()
    {
        await WaitFor(() => app.Database.Get<bool>(
            "select exists (select 1 from schedule_tasks where type like '%BackupDatabase%' and last_non_success_end_utc is not null)"), seconds: 30);

        Assert.Contains("failing-task", await app.Client.GetPage("/"));
        Assert.Contains("No such container", await app.Client.GetPage("/scheduletasks"));
        Assert.True(await app.Database.Get<bool>("select enabled from schedule_tasks where type like '%BackupDatabase%'"));
        Assert.Empty(Directory.GetFiles(Path.Combine(app.Folder, "App_Data", "Backups")));
    }
}
