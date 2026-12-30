using System.Text.RegularExpressions;
using ForeverNote.Tests.Infrastructure;
using System.Net;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

public class NotebooksTests(App app)
{
    private Task<HttpResponseMessage> Edit(string id, string name, string parentId = "") => app.Client.Post(
        "/Notebooks/EditNotebook", new() { ["NotebookId"] = id, ["Name"] = name, ["ParentNotebookId"] = parentId }, $"/notebooks/notebook/{id}");

    private Task<HttpResponseMessage> Delete(string id, string notes, string newNotebookId = "") => app.Client.Post(
        "/Notebooks/DeleteNotebook", new() { ["NotebookId"] = id, ["Notes"] = notes, ["NewNotebookId"] = newNotebookId });

    [Fact]
    public async Task Rename_and_move()
    {
        var parent = await app.AddNotebook(NewName("Parent"));
        var id = await app.AddNotebook(NewName());
        var name = NewName("Renamed");

        _ = await Edit(id, $"  {name} ", parent);

        Assert.Equal(name, await app.GetNotebook<string>(id, "name"));
        Assert.Equal(parent, await app.GetNotebook<string>(id, "parent_notebook_id"));
        Assert.Contains(name, await app.Client.GetPage("/notebooks"));
    }

    [Fact]
    public async Task Its_page_has_the_description_and_the_way_up()
    {
        var parent = NewName("Parent");
        var parentId = await app.AddNotebook(parent);
        var id = await app.AddNotebook(NewName(), parentId, "What <it> is for");

        var page = await app.Client.GetPage($"/notebooks/notebook/{id}");
        Assert.Contains("What &lt;it&gt; is for", page);
        Assert.Contains($"<a href=\"/notebooks/notebook/{parentId}\">{parent}</a>", page);
        Assert.Contains("What &lt;it&gt; is for", await app.Client.GetPage("/notebooks"));
    }

    [Fact]
    public async Task The_menu_remembers_what_is_open()
    {
        var id = await app.AddNotebook(NewName());
        _ = await app.AddNotebook(NewName("Child"), id);

        foreach (var isExpanded in new[] { true, false })
        {
            using var response = await app.Client.Post("/Notebooks/SetExpanded", new() { ["notebookId"] = id, ["isExpanded"] = isExpanded ? "true" : "false" });
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            var item = Regex.Match(await app.Client.GetPage("/tags"), $"<li[^>]*data-menu-item=\"notebook-{id}\"[^>]*>").Value;
            Assert.NotEqual("", item);
            Assert.Equal(isExpanded, item.Contains("menu-open"));
        }
        using var missing = await app.Client.Post("/Notebooks/SetExpanded", new() { ["notebookId"] = "nope", ["isExpanded"] = "true" });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Notebooks_have_the_order_that_was_chosen()
    {
        var parentId = await app.AddNotebook(NewName());
        var ids = new Dictionary<string, string>();
        foreach (var name in new[] { "C", "A", "B" })
            ids[name] = await app.AddNotebook(name, parentId);

        async Task<string> GetOrder()
        {
            // The menu, and the page with all notebooks
            var menu = await app.Client.GetPage("/tags");
            var page = await app.Client.GetPage("/notebooks");
            page = page[page.IndexOf("id=\"notebook-list\"")..];
            var order = string.Concat(ids.Keys.OrderBy(x => menu.IndexOf($"data-menu-item=\"notebook-{ids[x]}\"")));
            Assert.Equal(order, string.Concat(ids.Keys.OrderBy(x => page.IndexOf($"/notebooks/notebook/{ids[x]}\""))));
            return order;
        }
        async Task Move(string name, bool isUp)
        {
            using var response = await app.Client.Post("/Notebooks/MoveNotebook", new() { ["notebookId"] = ids[name], ["isUp"] = isUp ? "true" : "false" });
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        // By name, until one is moved
        Assert.Equal("ABC", await GetOrder());
        var updated = await app.Database.Get<DateTime>("select updated_on_utc from notebooks where id = $1", ids["C"]);
        await Move("C", isUp: true);
        Assert.Equal("ACB", await GetOrder());
        Assert.Equal(updated, await app.Database.Get<DateTime>("select updated_on_utc from notebooks where id = $1", ids["C"]));
        await Move("A", isUp: false);
        Assert.Equal("CAB", await GetOrder());
        // There is no place above the first one, or below the last one
        await Move("C", isUp: true);
        await Move("B", isUp: false);
        Assert.Equal("CAB", await GetOrder());

        // New ones come last, and so do ones that come from another notebook
        ids["0"] = await app.AddNotebook("0", parentId);
        Assert.Equal("CAB0", await GetOrder());
        ids["1"] = await app.AddNotebook("1");
        _ = await Edit(ids["1"], "1", parentId);
        Assert.Equal("CAB01", await GetOrder());
        // Another name doesn't change the place
        _ = await Edit(ids["A"], "Z", parentId);
        Assert.Equal("CAB01", await GetOrder());

        using var missing = await app.Client.Post("/Notebooks/MoveNotebook", new() { ["notebookId"] = "nope", ["isUp"] = "true" });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task The_sort_order_is_a_number_that_can_be_changed()
    {
        var parentId = await app.AddNotebook(NewName());
        var ids = new Dictionary<string, string>();
        foreach (var name in new[] { "A", "B", "C", "D" })
            ids[name] = await app.AddNotebook(name + parentId, parentId);
        Assert.Equal(999, await app.GetNotebook<int>(ids["A"], "display_order"));
        Task SetOrder(string name, int order) => app.Client.Post("/Notebooks/EditNotebook", new() { ["NotebookId"] = ids[name], ["ParentNotebookId"] = parentId, ["DisplayOrder"] = $"{order}" });
        Task<string?> GetOrders() => app.Database.Get<string>("select string_agg(left(name, 1) || display_order, ' ' order by display_order, name) from notebooks where parent_notebook_id = $1", parentId);

        await SetOrder("C", -5);
        await SetOrder("D", 10);
        Assert.Equal("C-5 D10 A999 B999", await GetOrders());
        Assert.Contains("value=\"-5\"", await app.Client.GetPage($"/Notebooks/EditNotebook?id={ids["C"]}"));
        var menu = await app.Client.GetPage("/tags");
        Assert.Equal("CDAB", string.Concat(ids.Keys.OrderBy(x => menu.IndexOf($"data-menu-item=\"notebook-{ids[x]}\""))));

        // Two trade their numbers. When that isn't enough, all are numbered, but the one at the top stays there.
        _ = await app.Client.Post("/Notebooks/MoveNotebook", new() { ["notebookId"] = ids["D"], ["isUp"] = "true" });
        Assert.Equal("D-5 C10 A999 B999", await GetOrders());
        _ = await app.Client.Post("/Notebooks/MoveNotebook", new() { ["notebookId"] = ids["B"], ["isUp"] = "true" });
        Assert.Equal("D-5 C2 B3 A4", await GetOrders());
    }

    [Fact]
    public async Task The_Inbox_is_at_the_top()
    {
        _ = await app.AddNote(NewName());
        Assert.Equal(-999, await app.Database.Get<int>("select display_order from notebooks where is_inbox"));
    }

    [Fact]
    public async Task A_notebook_can_not_be_moved_into_itself()
    {
        var name = NewName();
        var id = await app.AddNotebook(name);
        var child = await app.AddNotebook(NewName("Child"), id);

        _ = await Edit(id, name, child);
        _ = await Edit(id, name, id);
        _ = await Edit(id, name, "nope");

        Assert.Equal("", await app.GetNotebook<string>(id, "parent_notebook_id"));
    }

    [Fact]
    public async Task The_page_shows_the_notes_of_the_notebooks_inside()
    {
        var id = await app.AddNotebook(NewName());
        var child = await app.AddNotebook(NewName("Child"), id);
        var title = NewName("Note");
        _ = await app.AddNote(title, notebookId: child);

        Assert.Contains(title, await app.Client.GetPage($"/notebooks/notebook/{id}"));
    }

    [Fact]
    public async Task Delete_can_move_the_notes_to_the_trash()
    {
        var id = await app.AddNotebook(NewName());
        var child = await app.AddNotebook(NewName("Child"), id);
        var note = await app.AddNote(NewName("Note"), notebookId: child);

        _ = await Delete(id, "Trash");

        Assert.Equal(0L, await app.Database.Get<long>("select count(*) from notebooks where id in ($1, $2)", id, child));
        Assert.True(await app.GetNote<bool>(note, "is_deleted"));
    }

    [Fact]
    public async Task Delete_can_move_the_notes_to_another_notebook()
    {
        var id = await app.AddNotebook(NewName());
        var child = await app.AddNotebook(NewName("Child"), id);
        var other = await app.AddNotebook(NewName("Other"));
        var note = await app.AddNote(NewName("Note"), notebookId: child);

        // Not to one that is deleted too, and not without a choice
        _ = await Delete(id, "Move", child);
        _ = await Delete(id, "Move");
        _ = await Delete(id, "Nope");
        Assert.Equal(child, await app.GetNote<string>(note, "notebook_id"));
        Assert.NotNull(await app.GetNotebook<string>(id, "id"));

        _ = await Delete(id, "Move", other);
        Assert.Equal(other, await app.GetNote<string>(note, "notebook_id"));
        Assert.False(await app.GetNote<bool>(note, "is_deleted"));
        Assert.Null(await app.GetNotebook<string>(id, "id"));
    }

    [Fact]
    public async Task Delete_can_delete_the_notes()
    {
        var id = await app.AddNotebook(NewName());
        var note = await app.AddNote(NewName("Note"), notebookId: id);

        _ = await Delete(id, "Delete");

        Assert.Null(await app.GetNote<string>(note, "id"));
    }

    [Fact]
    public async Task Picture()
    {
        var name = NewName();
        var id = await app.AddNotebook(name);
        Task<HttpResponseMessage> Send(byte[] content) => app.Client.PostFile(
            "/Notebooks/EditNotebook", "Picture", content, "picture.png", new() { ["NotebookId"] = id, ["Name"] = name });

        _ = await Send(CreateImage(600, 300));
        var first = await app.GetNotebook<string>(id, "picture_id");
        using var picture = await app.Client.Get($"/notebooks/picture/{id}/{first}");
        using var bitmap = SkiaSharp.SKBitmap.Decode(await picture.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.Equal((128, 128), (bitmap.Width, bitmap.Height));
        // The middle of the image, not squeezed
        Assert.True(bitmap.GetPixel(20, 64).Red > 200);
        Assert.True(bitmap.GetPixel(108, 64).Blue > 200);

        // Something else changes nothing, and says so once
        _ = await Send("<svg/>"u8.ToArray());
        Assert.Equal(first, await app.GetNotebook<string>(id, "picture_id"));
        Assert.Contains("notebook-error", await app.Client.GetPage("/tags"));
        Assert.DoesNotContain("notebook-error", await app.Client.GetPage("/tags"));

        // Another one replaces it, and it goes with the notebook
        _ = await Send(CreateImage(200, 200));
        var second = await app.GetNotebook<string>(id, "picture_id");
        Assert.NotEqual(first, second);
        _ = await Delete(id, "Trash");
        Assert.Equal(0L, await app.Database.Get<long>("select count(*) from pictures where id in ($1, $2)", first!, second!));
    }
}
