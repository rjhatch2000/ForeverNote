using ForeverNote.Tests.Infrastructure;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

public class ReviewPageTests(OwnApp app, Infrastructure.Browser browser) : IClassFixture<OwnApp>
{
    [Fact]
    public async Task Clean_up_and_finish()
    {
        var (keep, later, gone) = (await app.AddTask(NewName("keep")), await app.AddTask(NewName("later")), await app.AddTask(NewName("gone")));
        await app.Database.Execute("update project_tasks set created_on_utc = now() - interval '60 days', updated_on_utc = now() - interval '50 days'");
        await using var page = await browser.Open(app, "/", new Screen(390, 844, true));
        await page.Press(page.Locate("#review-hint a"));
        await Expect(page.Locate("#review-old .task-item")).ToHaveCountAsync(3);
        await page.AssertFits();
        Microsoft.Playwright.ILocator Item(string id) => page.Locate($"#review-old [data-task-id='{id}']");
        Task<string?> Get(string id) => app.Database.Get<string>("select concat_ws('|', priority, is_deleted::text) from project_tasks where id = $1", id);

        await page.Press(Item(keep).Locator("button", new() { HasText = "Keep" }));
        await Expect(Item(keep)).ToContainTextAsync("Kept");
        await Expect(Item(keep).Locator("button", new() { HasText = "Undo" })).ToBeHiddenAsync();
        await page.Press(Item(later).Locator("button", new() { HasText = "Put Off" }));
        await Expect(Item(later)).ToContainTextAsync("Put off");
        Assert.Equal("6|false", await Get(later));

        await page.Press(Item(gone).Locator("button", new() { HasText = "Delete" }));
        await Expect(Item(gone)).ToContainTextAsync("Moved to the trash");
        await Expect(Item(gone).Locator("input")).ToBeDisabledAsync();
        await Expect(page.Locate("[data-menu-item=Tasks] p")).ToContainTextAsync("(2)");
        Assert.Equal("0|true", await Get(gone));
        await page.Press(Item(gone).Locator("button", new() { HasText = "Undo" }));
        await Expect(Item(gone).Locator("button", new() { HasText = "Delete" })).ToBeVisibleAsync();
        await Expect(Item(gone).Locator("input")).ToBeEnabledAsync();
        Assert.Equal("0|false", await Get(gone));

        _ = await page.Page.ReloadAsync();
        await Expect(page.Locate("#review-old .task-item")).ToHaveCountAsync(0);
        await page.Press(page.Locate("#review-finish"));
        await Expect(page.Locate("#review-finished")).ToBeVisibleAsync();
        await page.AssertFits();
        _ = await page.Page.GotoAsync("/");
        await Expect(page.Locate("#quick-note")).ToBeVisibleAsync();
        await Expect(page.Locate("#review-hint")).ToHaveCountAsync(0);
        Assert.Empty(page.Dialogs);
    }
}
