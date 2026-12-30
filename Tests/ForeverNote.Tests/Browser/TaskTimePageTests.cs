using ForeverNote.Tests.Infrastructure;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

public class TaskTimePageTests(OwnApp app, Infrastructure.Browser browser) : IClassFixture<OwnApp>
{
    [Fact]
    public async Task Pick_a_task_and_do_it()
    {
        var (first, second) = (NewName("first"), NewName("second"));
        var firstId = await app.AddTask(first, effort: "XS");
        _ = await app.AddTask(second, effort: "XXS");
        _ = await app.AddTask(NewName("long"), effort: "XL");
        await using var page = await browser.Open(app, "/", new Screen(390, 844, true));
        await page.AssertFits();
        await page.Press(page.Locate("#home-time a", "15 min"));
        await Expect(page.Locate("#time-tasks .task-item")).ToHaveCountAsync(2);
        await page.AssertFits();

        // Another one every time
        var picked = page.Locate(".task-picked .task-text");
        await page.Press(page.Locate("#task-pick"));
        await page.Page.EvaluateAsync("document.documentElement.dataset.bsTheme = 'dark'");
        await Expect(page.Locate(".task-picked")).ToHaveCSSAsync("background-color", "rgba(40, 167, 69, 0.2)");
        for (var i = 0; i < 3; i++)
        {
            var last = await picked.InnerTextAsync();
            await page.Press(page.Locate("#task-pick"));
            await Expect(picked).ToHaveTextAsync(last == first ? second : first);
        }

        // Not one that is done
        await page.Locate("#time-tasks .task-item", first).Locator("input").CheckAsync();
        await WaitFor(() => app.Database.Get<bool>("select completed_on_utc is not null from project_tasks where id = $1", firstId));
        for (var i = 0; i < 3; i++)
        {
            await page.Press(page.Locate("#task-pick"));
            await Expect(picked).ToHaveTextAsync(second);
        }
        _ = await page.Page.ReloadAsync();
        await Expect(page.Locate("#time-tasks .task-item")).ToHaveCountAsync(1);
        await Expect(page.Locate("#task-pick")).ToHaveCountAsync(0);
        Assert.Empty(page.Dialogs);
    }
}
