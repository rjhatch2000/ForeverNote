using ForeverNote.Tests.Infrastructure;
using System.Net;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// Has its own app, because emptying the trash deletes the notes of other tests too
/// </summary>
public class TrashTests(OwnApp app) : IClassFixture<OwnApp>
{
    [Fact]
    public async Task Delete_and_restore()
    {
        var title = NewName();
        var notebookId = await app.AddNotebook(NewName());
        var id = await app.AddNote(title, "text", notebookId);

        _ = await app.TrashNote(id);
        Assert.Contains(title, await app.Client.GetPage("/trash"));
        Assert.DoesNotContain(title, await app.Client.GetPage("/notes"));
        Assert.DoesNotContain(title, await app.Client.GetPage("/search?q=" + Uri.EscapeDataString(title)).ContinueWith(x => x.Result.Split("<section").Last()));

        _ = await app.Client.Post("/trash/Restore", new() { ["noteId"] = id });
        Assert.Contains(title, await app.Client.GetPage("/notes"));
        Assert.Equal(notebookId, await app.GetNote<string>(id, "notebook_id"));
    }

    [Fact]
    public async Task Restore_uses_the_Inbox_when_the_notebook_is_gone()
    {
        var notebookId = await app.AddNotebook(NewName());
        var id = await app.AddNote(NewName(), notebookId: notebookId);
        _ = await app.Client.Post("/Notebooks/DeleteNotebook", new() { ["NotebookId"] = notebookId, ["Notes"] = "Trash" });

        _ = await app.Client.Post("/trash/Restore", new() { ["noteId"] = id });

        Assert.True(await app.GetNotebook<bool>((await app.GetNote<string>(id, "notebook_id"))!, "is_inbox"));
    }

    [Fact]
    public async Task Only_notes_in_the_trash_can_be_deleted_forever()
    {
        var kept = await app.AddNote(NewName());
        var deleted = await app.AddNote(NewName());
        var emptied = await app.AddNote(NewName());

        _ = await app.Client.Post("/trash/DeleteForever", new() { ["noteId"] = kept });
        Assert.NotNull(await app.GetNote<string>(kept, "id"));

        _ = await app.TrashNote(deleted);
        _ = await app.Client.Post("/trash/DeleteForever", new() { ["noteId"] = deleted });
        Assert.Null(await app.GetNote<string>(deleted, "id"));

        _ = await app.TrashNote(emptied);
        _ = await app.Client.Post("/trash/Empty", []);
        Assert.Null(await app.GetNote<string>(emptied, "id"));
        Assert.NotNull(await app.GetNote<string>(kept, "id"));
    }
}
