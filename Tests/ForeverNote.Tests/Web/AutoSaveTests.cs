using ForeverNote.Tests.Infrastructure;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// Pages save by themselves while they are open. What arrives late, or from another page, may never undo a later change.
/// </summary>
public class AutoSaveTests(App app)
{
    /// <summary>A page that is open on a note</summary>
    private sealed class OpenPage(App app, string noteId, string version)
    {
        private readonly string _editorId = NewName("editor");
        public string Version { get; set; } = version;

        public static async Task<OpenPage> Open(App app, string noteId) => new(app, noteId,
            Regex.Match(await app.Client.GetPage($"/notes/note/{noteId}"), "name=\"Version\" value=\"([^\"]+)\"").Groups[1].Value);

        /// <param name="learns">Whether the answer arrives, with the version that the page has to send next</param>
        public async Task<HttpStatusCode> Save(string text, int number, bool learns = true)
        {
            using var response = await app.Client.Post("/Notes/AutoSave", new()
            {
                ["Note.Id"] = noteId, ["Note.Title"] = "Title", ["Note.Body"] = $"<p>{text}</p>", ["Note.BodyIsHtml"] = "true",
                ["Version"] = Version, ["EditorId"] = _editorId, ["SaveNumber"] = $"{number}",
            });
            if (response.IsSuccessStatusCode && learns)
                Version = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("version").GetString()!;
            return response.StatusCode;
        }
    }

    private Task<string?> GetBody(string id) => app.GetNote<string>(id, "body");

    [Fact]
    public async Task A_save_that_arrives_late_changes_nothing()
    {
        var id = await app.AddNote(NewName());
        var page = await OpenPage.Open(app, id);

        Assert.Equal(HttpStatusCode.OK, await page.Save("one", 1));
        Assert.Equal(HttpStatusCode.OK, await page.Save("three", 3));
        Assert.Equal(HttpStatusCode.OK, await page.Save("two", 2));

        Assert.Equal("<p>three</p>", await GetBody(id));
    }

    [Fact]
    public async Task A_page_can_save_again_before_it_got_the_answer()
    {
        var id = await app.AddNote(NewName());
        var page = await OpenPage.Open(app, id);

        Assert.Equal(HttpStatusCode.OK, await page.Save("one", 1, learns: false));
        Assert.Equal(HttpStatusCode.OK, await page.Save("two", 2, learns: false));

        Assert.Equal("<p>two</p>", await GetBody(id));
    }

    [Fact]
    public async Task Two_pages_on_the_same_note()
    {
        var id = await app.AddNote(NewName());
        var first = await OpenPage.Open(app, id);
        var second = await OpenPage.Open(app, id);

        Assert.Equal(HttpStatusCode.OK, await first.Save("first", 1));
        Assert.Equal(HttpStatusCode.Conflict, await second.Save("second", 1));
        Assert.Equal("<p>first</p>", await GetBody(id));

        // After the user chose to keep this one, the page sends the version that it got with the conflict
        second.Version = first.Version;
        Assert.Equal(HttpStatusCode.OK, await second.Save("second", 2));
        Assert.Equal(HttpStatusCode.Conflict, await first.Save("first again", 2));
        Assert.Equal("<p>second</p>", await GetBody(id));
    }

    [Fact]
    public async Task Two_pages_that_save_at_the_same_moment()
    {
        var id = await app.AddNote(NewName());
        var pages = new[] { await OpenPage.Open(app, id), await OpenPage.Open(app, id), await OpenPage.Open(app, id) };

        var results = await Task.WhenAll(pages.Select((x, i) => x.Save($"page {i}", 1)));

        var winner = Assert.Single(Enumerable.Range(0, 3), i => results[i] == HttpStatusCode.OK);
        Assert.Equal($"<p>page {winner}</p>", await GetBody(id));
    }

    [Fact]
    public async Task A_note_in_the_trash_is_not_changed()
    {
        var id = await app.AddNote(NewName(), "text");
        var page = await OpenPage.Open(app, id);
        _ = await app.TrashNote(id);

        Assert.Equal(HttpStatusCode.NotFound, await page.Save("late", 1));

        Assert.Equal("text", await GetBody(id));
        Assert.True(await app.GetNote<bool>(id, "is_deleted"));
    }
}
