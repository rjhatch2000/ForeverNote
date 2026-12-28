using ForeverNote.Tests.Infrastructure;
using System.Net;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// Has its own app, because most lists have the notes of all tests, and the order is for all lists
/// </summary>
public class NoteListTests(OwnApp app) : IClassFixture<OwnApp>
{
    private static List<string> GetIds(string html) => [.. Regex.Matches(html, "data-listed-note-id=\"([^\"]+)\"").Select(x => x.Groups[1].Value)];

    private static bool HasMore(string html) => html.Contains("class=\"more-notes ");

    private async Task<string> GetMore(string kind, string value, IEnumerable<string> loadedIds, string activeNoteId = "")
    {
        using var response = await app.Client.Post("/notes/more", new() { ["kind"] = kind, ["value"] = value, ["activeNoteId"] = activeNoteId, ["loadedIds"] = string.Join(',', loadedIds) });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    [Fact]
    public async Task Every_list_comes_in_parts_of_20()
    {
        var word = NewName("w").Replace(" ", "");
        var notebookId = await app.AddNotebook(NewName());
        var ids = await app.AddNotes(45, word, notebookId, word);
        _ = await app.Database.Get<string>("update notes set show_on_home_page = true where notebook_id = $1 returning id", notebookId);
        ids.Reverse();

        foreach (var (kind, value, url) in new[]
        {
            ("All", "", "/notes"), ("Recent", "", "/recent"), ("Pinned", "", "/pinned"), ("Notebook", notebookId, $"/notebooks/notebook/{notebookId}"),
            ("Tag", word, $"/tags/notes?tag={word}"), ("Search", word, $"/search?q={word}"),
        })
        {
            var page = await app.Client.GetPage(url);
            Assert.Contains($"data-kind=\"{kind}\" data-value=\"{value}\"", page);
            var loaded = GetIds(page);
            Assert.Equal(20, loaded.Count);
            while (HasMore(page))
            {
                page = await GetMore(kind, value, loaded);
                Assert.InRange(GetIds(page).Count, 1, 20);
                loaded.AddRange(GetIds(page));
            }
            // The other tests can have notes in the first three
            Assert.Equal(ids, loaded.Where(ids.Contains));
            Assert.Equal(loaded.Count, loaded.Distinct().Count());
        }
        Assert.Contains("45 notes found", await app.Client.GetPage($"/search?q={word}"));

        _ = await app.Database.Get<string>("update notes set is_deleted = true where notebook_id = $1 returning id", notebookId);
        var trash = await app.Client.GetPage("/trash");
        Assert.Equal(20, GetIds(trash).Count);
        var more = await GetMore("Trash", "", GetIds(trash));
        Assert.Contains($"/trash/{GetIds(more)[0]}", more);
        var last = await GetMore("Trash", "", [.. GetIds(trash), .. GetIds(more)]);
        Assert.Equal(ids, new[] { trash, more, last }.SelectMany(GetIds).Where(ids.Contains));
        Assert.DoesNotContain("note-pin", more);
    }

    [Fact]
    public async Task Nothing_is_missed_when_the_list_changes()
    {
        var notebookId = await app.AddNotebook(NewName());
        var ids = await app.AddNotes(30, "Note", notebookId);
        ids.Reverse();
        var loaded = GetIds(await app.Client.GetPage($"/notebooks/notebook/{notebookId}"));
        Assert.Equal(ids.Take(20), loaded);

        // Three of the first ones are gone, one of the others goes to the top, and there is a new one
        foreach (var id in ids.Take(3))
            _ = await app.TrashNote(id);
        _ = await app.SaveNote(ids[25], "Changed", "<p>a</p>", notebookId);
        var added = await app.AddNote("New", notebookId: notebookId);

        var more = await GetMore("Notebook", notebookId, loaded);
        Assert.Equal([added, ids[25], .. ids.Skip(20).Where(x => x != ids[25])], GetIds(more));
        Assert.False(HasMore(more));
    }

    [Fact]
    public async Task Next_to_an_open_note_its_card_is_there()
    {
        var notebookId = await app.AddNotebook(NewName());
        var ids = await app.AddNotes(45, "Note", notebookId);
        ids.Reverse();

        var page = await app.Client.GetPage($"/notebooks/notebook/{notebookId}/{ids[20]}");
        Assert.Equal(ids.Take(40), GetIds(page));
        Assert.Contains($"data-active-note-id=\"{ids[20]}\"", page);
        Assert.Equal(20, GetIds(await app.Client.GetPage($"/notebooks/notebook/{notebookId}/{ids[19]}")).Count);

        var more = await GetMore("Notebook", notebookId, GetIds(page), ids[20]);
        Assert.Equal(ids.Skip(40), GetIds(more));
        Assert.Contains("card-outline", more);
    }

    [Fact]
    public async Task The_order_that_was_chosen()
    {
        var notebookId = await app.AddNotebook(NewName());
        var ids = await app.AddNotes(25, "Note", notebookId);

        using (var response = await app.Client.Post("/Notes/SetSort", new() { ["orderBy"] = "TitleAscending" }, $"/notebooks/notebook/{notebookId}"))
            Assert.Equal($"/notebooks/notebook/{notebookId}", response.Headers.Location!.ToString());
        try
        {
            // Something else changes nothing
            _ = await app.Client.Post("/Notes/SetSort", new() { ["orderBy"] = "nope" });
            var page = await app.Client.GetPage($"/notebooks/notebook/{notebookId}");
            Assert.Equal(ids.Take(20), GetIds(page));
            Assert.Equal(ids.Skip(20), GetIds(await GetMore("Notebook", notebookId, GetIds(page))));
        }
        finally
        {
            _ = await app.Client.Post("/Notes/SetSort", new() { ["orderBy"] = "UpdatedDateDescending" });
        }
    }

    [Fact]
    public async Task Recent_starts_with_the_one_that_was_opened_last()
    {
        var ids = await app.AddNotes(3, NewName());
        _ = await app.Client.GetPage($"/notes/note/{ids[0]}");

        Assert.Equal([ids[0], ids[2], ids[1]], GetIds(await app.Client.GetPage("/recent")).Where(ids.Contains));
    }

    [Fact]
    public async Task What_can_not_be_asked()
    {
        using (var response = await app.Client.Post("/notes/more", new() { ["kind"] = "nope" }))
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(GetIds(await GetMore("Notebook", "');alert(1)//", [])));
        Assert.Empty(GetIds(await GetMore("Search", "", [])));
    }
}
