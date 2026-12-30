using ForeverNote.Tests.Infrastructure;
using System.Net;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// Has its own app, because the settings are for all pages
/// </summary>
public class SettingsTests(OwnApp app) : IClassFixture<OwnApp>
{
    private Task<HttpResponseMessage> Save(string appName = "Forever Note", bool showInside = true, string maxMegabytes = "20", string height = "140") => app.Client.Post(
        "/settings", new() { ["AppName"] = appName, ["ShowNotesOfNotebooksInside"] = showInside ? "true" : "false", ["MaxImageMegabytes"] = maxMegabytes, ["ImageHeight"] = height });

    // One test, because each step changes the same settings
    [Fact]
    public async Task Settings()
    {
        using (var response = await Save(appName: "My <Notes>"))
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("Tags - My &lt;Notes&gt;", await app.Client.GetPage("/tags"));

        foreach (var response in new[] { await Save(appName: " "), await Save(maxMegabytes: "0"), await Save(maxMegabytes: "101"), await Save(height: "7") })
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Tags - My &lt;Notes&gt;", await app.Client.GetPage("/tags"));

        var parent = await app.AddNotebook(NewName());
        var child = await app.AddNotebook(NewName("Child"), parent);
        var title = NewName("Note");
        var id = await app.AddNote(title, notebookId: child);
        _ = await Save(showInside: false, maxMegabytes: "1");
        Assert.DoesNotContain(title, await app.Client.GetPage($"/notebooks/notebook/{parent}"));
        Assert.Contains(title, await app.Client.GetPage($"/notebooks/notebook/{child}"));

        using var tooLarge = await app.Client.PostFile($"/notes/images/{id}", "file", new byte[1024 * 1024 + 1], "a.png");
        Assert.Equal(HttpStatusCode.BadRequest, tooLarge.StatusCode);
        Assert.Contains("1 MB", await tooLarge.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }
}
