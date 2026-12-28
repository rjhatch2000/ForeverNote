using ForeverNote.Tests.Infrastructure;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

public class RewardPageTests(OwnApp app, Infrastructure.Browser browser) : IClassFixture<OwnApp>
{
    [Fact]
    public async Task Earn_a_reward_and_take_it()
    {
        var (one, two, treat) = (NewName("one"), NewName("two"), NewName("treat"));
        _ = await app.AddTask(one, effort: "XS");
        _ = await app.AddTask(two);
        await using var page = await browser.Open(app, "/tasks/rewards", new Screen(390, 844, true));
        await page.Locate("#reward-every").FillAsync("1");
        await page.Press(page.Locate("#reward-form button"));
        await Expect(page.Locate("#reward-status")).ToContainTextAsync("No reward yet");
        await page.Locate("#add-tasks textarea").FillAsync(treat + "\nanother");
        await page.Press(page.Locate("#add-tasks [type=submit]"));
        await Expect(page.Locate("#rewards .task-item")).ToHaveCountAsync(2);
        await page.AssertFits();
        // With another weight, the font doesn't have this icon
        await Expect(page.Locate("#rewards .fa-gift").First).ToHaveCSSAsync("font-weight", "900");

        _ = await page.Page.GotoAsync("/tasks");
        await page.Locate(".task-item", one).Locator("input").CheckAsync();
        var message = page.Locate("#reward-message .alert");
        await Expect(message).ToContainTextAsync("You earned a reward!");
        await page.AssertInScreen(message);
        await page.AssertFits();
        await page.Locate(".task-item", one).Locator("input").UncheckAsync();
        await Expect(message).ToHaveCountAsync(0);

        // Also with the hat
        _ = await page.Page.GotoAsync("/hat/new");
        await page.Locate("#hat-name").FillAsync("work");
        await page.Locate("#hat-reward").SelectOptionAsync("false");
        await page.Press(page.Locate("#hat-form [type=submit]"));
        await page.Press(page.Locate("button", "Draw a Task"));
        await page.Press(page.Locate("button", "Done"));
        await Expect(page.Locate("#hat-done")).ToContainTextAsync("You earned a reward!");
        await page.Press(page.Locate("#hat-done a"));

        await Expect(page.Locate("#reward-status")).ToContainTextAsync("You can take a reward");
        await page.Press(page.Locate("#task-pick"));
        await Expect(page.Locate("#rewards .task-picked")).ToHaveCountAsync(1);
        await page.Locate("#rewards .task-item", treat).Locator("input").CheckAsync();
        await Expect(page.Locate("#reward-status")).ToContainTextAsync("No reward yet");
        await Expect(message).ToHaveCountAsync(0);
        Assert.Empty(page.Dialogs);
    }
}
