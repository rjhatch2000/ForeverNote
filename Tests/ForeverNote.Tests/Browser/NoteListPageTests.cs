using ForeverNote.Tests.Infrastructure;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

public class NoteListPageTests(App app, Infrastructure.Browser browser)
{
    private static Task ScrollDown(TestPage page) => page.Page.EvaluateAsync("window.scrollTo(0, document.documentElement.scrollHeight)");

    [Fact]
    public async Task Scrolling_down_loads_the_rest()
    {
        var notebookId = await app.AddNotebook(NewName());
        var ids = await app.AddNotes(65, "Note", notebookId);
        await using var page = await browser.Open(app, $"/notebooks/notebook/{notebookId}", new Screen(390, 700, true));
        var cards = page.Locate("[data-listed-note-id]");

        // Not before it is needed
        await Task.Delay(700, TestContext.Current.CancellationToken);
        await Expect(cards).ToHaveCountAsync(20);
        await ScrollDown(page);
        await Expect(cards).ToHaveCountAsync(40);
        await Task.Delay(700, TestContext.Current.CancellationToken);
        await Expect(cards).ToHaveCountAsync(40);

        // A problem is shown, and doesn't start over by itself
        await page.Page.RouteAsync("**/notes/more", x => x.AbortAsync());
        await ScrollDown(page);
        await Expect(page.Locate(".more-notes-status")).ToHaveTextAsync("The server could not be reached.");
        await page.Page.UnrouteAsync("**/notes/more");
        await page.Press(page.Locate(".more-notes button"));
        await Expect(cards).ToHaveCountAsync(60);

        // Back from a note, it is at the same place
        var card = page.Locate($"[data-listed-note-id='{ids[10]}']");
        await card.ScrollIntoViewIfNeededAsync();
        var before = (await card.BoundingBoxAsync())!.Y;
        await page.Press(card.Locator(".note-short-body, .card-header").First);
        await Expect(page.Editor).ToBeVisibleAsync();
        _ = await page.Page.GoBackAsync();
        await Expect(card).ToBeInViewportAsync();
        Assert.InRange((await card.BoundingBoxAsync())!.Y, before - 60, before + 60);

        await ScrollDown(page);
        await Expect(cards).ToHaveCountAsync(65);
        await Expect(page.Locate(".more-notes")).ToHaveCountAsync(0);
        Assert.Equal(65, await page.Page.EvaluateAsync<int>("new Set([...document.querySelectorAll('[data-listed-note-id]')].map(x => x.dataset.listedNoteId)).size"));
    }

    [Fact]
    public async Task A_large_screen_is_filled()
    {
        var notebookId = await app.AddNotebook(NewName());
        _ = await app.AddNotes(65, "Note", notebookId);
        await using var page = await browser.Open(app, $"/notebooks/notebook/{notebookId}", new Screen(2560, 3000, false));

        await Expect(page.Locate("[data-listed-note-id]")).ToHaveCountAsync(65);
    }

    [Fact]
    public async Task Cards_are_next_to_each_other()
    {
        var notebookId = await app.AddNotebook(NewName());
        foreach (var id in await app.AddNotes(4, "Note", notebookId))
            _ = await app.Client.Post("/Notes/SetPinned", new() { ["noteId"] = id, ["isPinned"] = "true" });
        await using var page = await browser.Open(app, "/tags");

        foreach (var url in new[] { "/pinned", $"/notebooks/notebook/{notebookId}" })
        {
            _ = await page.Page.GotoAsync(url);
            var cards = page.Locate("[data-listed-note-id]");
            var first = (await cards.Nth(0).BoundingBoxAsync())!;
            var fourth = (await cards.Nth(3).BoundingBoxAsync())!;
            Assert.Equal(first.Y, fourth.Y);
            Assert.True(fourth.X > first.X + 2 * first.Width);
        }
    }

    [Theory]
    [InlineData(1300, 900)]
    [InlineData(844, 390)]
    public async Task The_list_next_to_a_note_scrolls_by_itself(int width, int height)
    {
        var notebookId = await app.AddNotebook(NewName());
        var ids = await app.AddNotes(65, "Note", notebookId);
        var longId = await app.AddHtmlNote("Long", string.Concat(Enumerable.Repeat("<p>a</p>", 100)), notebookId);
        await using var page = await browser.Open(app, $"/notebooks/notebook/{notebookId}/{longId}", new Screen(width, height, false));
        var list = page.Locate("#side-notes");
        var cards = list.Locator("[data-listed-note-id]");
        async Task AssertFillsWindow()
        {
            // The height follows a scroll event
            await page.Page.EvaluateAsync("new Promise(x => requestAnimationFrame(() => requestAnimationFrame(x)))");
            var box = (await list.BoundingBoxAsync())!;
            Assert.InRange(box.Y, 0, height / 2);
            Assert.InRange(box.Y + box.Height, height - 12, height);
        }

        await Expect(cards).ToHaveCountAsync(20);
        await AssertFillsWindow();
        await list.HoverAsync();
        // Before the end is there
        await page.Page.Mouse.WheelAsync(0, await list.EvaluateAsync<int>("x => x.scrollHeight - x.clientHeight - 600"));
        await Expect(cards).ToHaveCountAsync(40);
        Assert.Equal(0, await page.Page.EvaluateAsync<int>("window.scrollY"));

        // Next to the end of a long note, it is still there
        await ScrollDown(page);
        await page.Page.WaitForFunctionAsync("window.scrollY > 500 && document.getElementById('side-notes').getBoundingClientRect().top < 20");
        // At the very end, the footer pushes it up a little
        Assert.InRange((await list.BoundingBoxAsync())!.Y, -80, 20);
        await page.Page.EvaluateAsync("window.scrollBy(0, -200)");
        await AssertFillsWindow();
        await page.Page.EvaluateAsync("window.scrollTo(0, 0)");

        // The next note has its card at the same place
        var card = page.Locate($"[data-listed-note-id='{ids[32]}']");
        await card.ScrollIntoViewIfNeededAsync();
        var before = (await card.BoundingBoxAsync())!.Y;
        await card.Locator(".card-header .note-title").ClickAsync();
        await page.Page.WaitForURLAsync($"**/{ids[32]}");
        await Expect(card).ToBeInViewportAsync();
        Assert.InRange((await card.BoundingBoxAsync())!.Y, before - 3, before + 3);
        await AssertFillsWindow();

        // Opened from somewhere else, it is in view too
        _ = await page.Page.GotoAsync($"/notebooks/notebook/{notebookId}/{ids[5]}");
        await Expect(page.Locate($"[data-listed-note-id='{ids[5]}']")).ToBeInViewportAsync();
        Assert.Equal(0, await page.Page.EvaluateAsync<int>("window.scrollY"));
        Assert.Equal("pointer", await cards.First.Locator(".card-body").EvaluateAsync<string>("x => getComputedStyle(x).cursor"));
    }

    [Fact]
    public async Task The_footer_is_at_the_bottom()
    {
        await using var page = await browser.Open(app, "/tags", new Screen(1300, 900, false));
        var footer = page.Locate(".main-footer");
        await Expect(footer).ToContainTextAsync($"{DateTime.Now.Year} Forever Note");
        Assert.Matches(@"Version \d+\.\d+\.\d+( \([0-9a-f]{7}\))?", await footer.InnerTextAsync());

        // Also below a long page, and next to the menu
        var notebookId = await app.AddNotebook(NewName());
        var id = await app.AddHtmlNote("Long", string.Concat(Enumerable.Repeat("<p>a</p>", 100)), notebookId);
        foreach (var url in new[] { "/tags", $"/notebooks/notebook/{notebookId}/{id}" })
        {
            _ = await page.Page.GotoAsync(url);
            await ScrollDown(page);
            var box = (await footer.BoundingBoxAsync())!;
            Assert.InRange(box.Y + box.Height, 895, 901);
            Assert.True(box.X >= 249);
            var content = (await page.Locate(".content-wrapper").BoundingBoxAsync())!;
            Assert.InRange(box.Y, content.Y + content.Height - 1, content.Y + content.Height + 1);
        }
    }

    [Fact]
    public async Task Move_a_notebook_from_the_menu()
    {
        var parentId = await app.AddNotebook(NewName());
        var first = await app.AddNotebook("First", parentId);
        var second = await app.AddNotebook("Second", parentId);
        await using var page = await browser.Open(app, $"/notebooks/notebook/{parentId}");
        var toggle = page.Locate($"[data-menu-item='notebook-{parentId}'] > .nav-link .menu-toggle");
        if (!await page.Locate($"[data-menu-item='notebook-{first}']").IsVisibleAsync())
            await toggle.ClickAsync();
        var items = page.Locate($"[data-menu-item='notebook-{parentId}'] > ul > li");
        async Task<Microsoft.Playwright.ILocator> Open(string id)
        {
            var actions = page.Locate($".notebook-actions[data-notebook-id='{id}']");
            await actions.Locator("> .btn").ClickAsync();
            return actions;
        }

        var actions = await Open(first);
        await Expect(actions.Locator("[data-notebook-action=move-up]")).ToBeDisabledAsync();
        await actions.Locator("[data-notebook-action=move-down]").ClickAsync();
        await Expect(items.First).ToHaveAttributeAsync("data-menu-item", $"notebook-{second}");
        await Expect(actions.Locator("> .btn")).ToBeFocusedAsync();

        actions = await Open(first);
        await Expect(actions.Locator("[data-notebook-action=move-down]")).ToBeDisabledAsync();
        _ = await page.Page.ReloadAsync();
        await Expect(items.First).ToHaveAttributeAsync("data-menu-item", $"notebook-{second}");
    }
}
