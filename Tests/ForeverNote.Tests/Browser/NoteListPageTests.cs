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
}
