using ForeverNote.Tests.Infrastructure;
using System.Diagnostics;
using System.IO.Compression;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Browser;

/// <summary>
/// Has its own app: a page of another test could show the alert first, and then the plugin doesn't
/// </summary>
public class FirefoxPluginTests(OwnApp app) : IClassFixture<OwnApp>
{
    // Like the user does it, with the script in scripts
    private static async Task<string> Pack(string folder)
    {
        var start = new ProcessStartInfo("powershell",
            ["-NoProfile", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(Paths.Repository, "scripts", "Pack-Plugin.ps1"), "-Folder", folder])
        {
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        using var process = Process.Start(start)!;
        var error = await process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        Assert.True(process.ExitCode == 0, error);
        return Assert.Single(Directory.GetFiles(folder, "*.zip"));
    }

    [Theory]
    [InlineData("Mozilla Firefox")]
    [InlineData("Firefox Developer Edition")]
    public async Task Install_connect_and_save_a_page(string name)
    {
        var program = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), name, "firefox.exe");
        Assert.SkipUnless(File.Exists(program), $"{name} isn't installed.");

        var file = await Pack(Directory.CreateDirectory(Path.Combine(app.Folder, Path.GetRandomFileName())).FullName);
        using (var zip = ZipFile.OpenRead(file))
        {
            Assert.Contains("manifest.json", zip.Entries.Select(x => x.FullName));
            Assert.Contains("lib/readability/Readability.js", zip.Entries.Select(x => x.FullName));
        }
        var title = NewName("Firefox");
        var website = Path.Combine(app.Folder, "wwwroot", Path.GetFileNameWithoutExtension(Path.GetRandomFileName()));
        _ = Directory.CreateDirectory(website);
        await File.WriteAllBytesAsync(Path.Combine(website, "photo.png"), CreateImage(200, 100), TestContext.Current.CancellationToken);
        var text = string.Concat(Enumerable.Repeat("The river was high that year, and the old bridge moved with the water. ", 9));
        await File.WriteAllTextAsync(Path.Combine(website, "page.html"),
            $"<title>{title}</title><nav>Menu</nav><article><h1>{title}</h1><p>{text}</p><img src=photo.png alt=Bridge><p>{text}</p><p>{text}</p></article>",
            TestContext.Current.CancellationToken);

        await using var firefox = await Firefox.Start(program);
        await firefox.Install(file);

        await firefox.OpenOptions();
        // The page fills in what it knows first
        await WaitFor(async () => await firefox.RunInPage("return document.querySelector('#address').value") != "");
        _ = await firefox.RunInPage("document.querySelector('#address').value = args[0]; document.querySelector('#key').value = args[1]",
            app.Address, await app.AddKey(NewName("Firefox"), canSeeAlerts: true));
        var alert = await app.AddAlert(await app.AddNote(NewName("Firefox alert")), DateTime.UtcNow.AddSeconds(5), "Firefox", delivery: 2);
        await firefox.Click("button[type=submit]");
        await firefox.ExpectInPage("#message", "Connected");

        // Without a page of ForeverNote; it goes off by itself
        await firefox.Open("about:blank");
        await WaitFor(() => app.Database.Get<bool>("select shown_on_utc is not null from note_alerts where id = $1", alert), seconds: 20);
        await firefox.OpenOptions();
        Assert.Contains(alert, await firefox.RunInPage("return Object.keys(await window.chrome.notifications.getAll()).join()"));

        // In Firefox the permissions can be taken away, and then the plugin asks for them
        await firefox.RemovePermissions();
        await firefox.Open($"{app.Address}/{Path.GetFileName(website)}/page.html");
        await firefox.OpenPopup();
        await firefox.ExpectInPopup("#message", "Click Connect in the settings");
        await firefox.OpenOptions();
        await WaitFor(async () => await firefox.RunInPage("return document.querySelector('#key').value") != "");
        await firefox.Click("button[type=submit]");
        await firefox.Allow();
        await firefox.ExpectInPage("#message", "Connected");
        await firefox.Click("#images");
        await firefox.Allow();
        await WaitFor(async () => await firefox.RunInPage("return document.querySelector('#images').checked") == "true");

        await firefox.Open($"{app.Address}/{Path.GetFileName(website)}/page.html");
        await firefox.OpenPopup();
        await firefox.ExpectInPopup("#preview", "The river was high");
        await firefox.ExpectInPopup("#images-label", "(1)");
        _ = await firefox.RunInPopup("document.querySelector('#save').click()");
        await firefox.ExpectInPopup("#message", "Saved.");

        var id = (await app.Database.Get<string>("select id from notes where title = $1", title))!;
        var body = await app.GetNote<string>(id, "body");
        Assert.Contains("The river was high", body);
        Assert.DoesNotContain("Menu", body);
        Assert.Equal(1L, await app.Database.Get<long>("select count(*) from pictures where object_id = $1", id));
    }
}
