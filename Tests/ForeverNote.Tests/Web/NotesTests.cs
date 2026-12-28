using ForeverNote.Tests.Infrastructure;
using System.Net;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

public class NotesTests(App app)
{
    [Fact]
    public async Task A_note_without_a_notebook_goes_to_the_Inbox()
    {
        var id = await app.AddNote(NewName());

        var notebookId = await app.GetNote<string>(id, "notebook_id");
        Assert.True(await app.GetNotebook<bool>(notebookId!, "is_inbox"));
    }

    [Fact]
    public async Task Saving_changes_the_note_and_cleans_the_text()
    {
        var notebookId = await app.AddNotebook(NewName());
        var id = await app.AddNote(NewName(), "old", notebookId);
        var title = NewName("<b>New</b>");

        var response = await app.SaveNote(id, title, "<p>new<script>alert(1)</script></p>", notebookId);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(title, await app.GetNote<string>(id, "title"));
        Assert.Equal("<p>new</p>", await app.GetNote<string>(id, "body"));
        var page = await app.Client.GetPage($"/notes/note/{id}");
        Assert.Contains(WebUtility.HtmlEncode(title), page);
        Assert.DoesNotContain(title, page);
    }

    [Fact]
    public async Task Moving_a_note_to_another_notebook()
    {
        var from = await app.AddNotebook(NewName("From"));
        var to = await app.AddNotebook(NewName("To"));
        var title = NewName();
        var id = await app.AddNote(title, notebookId: from);

        var response = await app.SaveNote(id, title, "<p>a</p>", to, referrer: $"/notebooks/notebook/{from}/{id}");

        Assert.Equal($"/notebooks/notebook/{to}/{id}", response.Headers.Location!.ToString());
        Assert.Contains(title, await app.Client.GetPage($"/notebooks/notebook/{to}"));
        Assert.DoesNotContain(title, await app.Client.GetPage($"/notebooks/notebook/{from}"));
    }

    [Fact]
    public async Task Saving_by_itself_never_overwrites_a_change_from_elsewhere()
    {
        var title = NewName();
        var id = await app.AddHtmlNote(title, "<p>first</p>");
        var version = System.Text.RegularExpressions.Regex.Match(
            await app.Client.GetPage($"/notes/note/{id}"), "name=\"Version\" value=\"([^\"]+)\"").Groups[1].Value;
        _ = await app.SaveNote(id, title, "<p>elsewhere</p>");

        var response = await app.Client.Post("/Notes/AutoSave", new()
        {
            ["Note.Id"] = id, ["Note.Title"] = title, ["Note.Body"] = "<p>mine</p>", ["Note.BodyIsHtml"] = "true",
            ["Version"] = version, ["EditorId"] = "test", ["SaveNumber"] = "1",
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("<p>elsewhere</p>", await app.GetNote<string>(id, "body"));
    }

    [Fact]
    public async Task Pinned_notes_are_on_the_pinned_page()
    {
        var title = NewName();
        var id = await app.AddNote(title);

        _ = await app.Client.Post("/Notes/SetPinned", new() { ["noteId"] = id, ["isPinned"] = "true" });
        Assert.Contains(title, await app.Client.GetPage("/pinned"));

        _ = await app.Client.Post("/Notes/SetPinned", new() { ["noteId"] = id, ["isPinned"] = "false" });
        Assert.DoesNotContain(title, await app.Client.GetPage("/pinned"));
    }

    [Fact]
    public async Task Tags_of_a_note()
    {
        var name = NewName("Tag");
        var title = NewName();
        var id = await app.AddNote(title, tags: $"{name}, #{name.ToUpperInvariant()}, c#/d?&e");

        Assert.Equal(2, await app.GetNote<int>(id, "cardinality(note_tags)"));
        Assert.Contains(name, await app.Client.GetPage("/tags"));
        Assert.Contains(title, await app.Client.GetPage("/tags/notes?tag=" + Uri.EscapeDataString(name)));
        Assert.Contains(title, await app.Client.GetPage("/tags/notes?tag=" + Uri.EscapeDataString("c#/d?&e")));
    }

    [Fact]
    public async Task Search_needs_all_words_and_ignores_the_HTML()
    {
        var word = NewName("w").Replace(" ", "");
        var title = NewName();
        _ = await app.AddHtmlNote(title, $"<p style=\"text-align: center\">{word} green tea</p>");

        Assert.Contains(title, await app.Client.GetPage($"/search?q={word}+GREEN"));
        Assert.Contains(title, await app.Client.GetPage($"/search?q={word}+%22green+tea%22"));
        Assert.DoesNotContain(title, await app.Client.GetPage($"/search?q={word}+%22tea+green%22"));
        Assert.DoesNotContain(title, await app.Client.GetPage($"/search?q={word}+text-align"));
        Assert.DoesNotContain(title, await app.Client.GetPage($"/search?q={word}+%25"));
    }

    [Fact]
    public async Task Search_finds_the_titles_of_images()
    {
        var word = NewName("p").Replace(" ", "");
        var id = await app.AddNote(NewName(), "about tea");
        _ = await app.Client.PostFile($"/notes/images/{id}", "file", CreateImage(20, 20), "photo.png");
        _ = await app.Client.PostFile($"/notes/images/{id}", "file", CreateImage(20, 20), "other.png");
        var pictureId = await app.Database.Get<string>("select id from pictures where object_id = $1 and title_attribute like 'photo%'", id);
        Assert.Contains("0 notes found", await app.Client.GetPage($"/search?q={word}"));

        _ = await app.Client.Post($"/notes/images/{id}/{pictureId}/update", new() { ["title"] = $"Bridge <{word}>", ["description"] = "" });

        var page = await app.Client.GetPage($"/search?q=TEA+{word.ToUpperInvariant()}");
        Assert.Contains("1 note found", page);
        Assert.Contains($"Bridge &lt;<mark class=\"p-0\">{word}</mark>&gt;", page);
        Assert.DoesNotContain("other", page);
        _ = await app.Client.Post($"/notes/images/{id}/{pictureId}/remove", []);
        Assert.Contains("0 notes found", await app.Client.GetPage($"/search?q={word}"));
    }

    [Fact]
    public async Task Search_finds_notebooks()
    {
        var word = NewName("d").Replace(" ", "");
        var parent = NewName("Garden");
        var name = NewName("Plants");
        var id = await app.AddNotebook(name, await app.AddNotebook(parent), $"Seeds & <b>{word}</b>");
        _ = await app.AddNote(NewName(), word);

        var page = await app.Client.GetPage($"/search?q={word}");
        Assert.Contains("1 note and 1 notebook found", page);
        Assert.Contains($"href=\"/notebooks/notebook/{id}\" class=\"list-group-item", page);
        Assert.Contains($"Seeds &amp; &lt;b&gt;<mark class=\"p-0\">{word}</mark>&lt;/b&gt;", page);
        // Every word, in the name or the description
        Assert.Contains("0 notes and 1 notebook found", await app.Client.GetPage($"/search?q=plants+{word}"));
        Assert.Contains("0 notes found", await app.Client.GetPage($"/search?q=coffee+{word}"));
        Assert.DoesNotContain("found-notebooks", await app.Client.GetPage("/search?q="));
    }

    [Fact]
    public async Task Pages_that_do_not_exist_go_back_to_the_list()
    {
        foreach (var (url, target) in new[]
        {
            ("/notes/note/nope", "/notes"), ("/notebooks/notebook/nope", "/notebooks"), ("/trash/nope", "/trash"),
            ("/pinned/nope", "/pinned"), ("/tags/notes?tag=nope", "/tags"),
        })
        {
            using var response = await app.Client.Get(url);
            Assert.Equal(target, response.Headers.Location?.ToString(), ignoreCase: true);
        }
    }
}
