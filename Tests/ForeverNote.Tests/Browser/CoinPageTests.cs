using ForeverNote.Tests.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

public class CoinPageTests(App app, Infrastructure.Browser browser)
{
    [Fact]
    public async Task Flip_and_roll()
    {
        await using var page = await browser.Open(app, "/hat", new Screen(390, 844, true));
        await page.AssertFits();
        await page.Press(page.Locate("a", "Coin & Dice"));
        await Expect(page.Locate("#dice .die")).ToHaveTextAsync(["?"]);

        // The numbers that the browser gives next
        await page.Page.EvaluateAsync("() => { window.next = []; crypto.getRandomValues = x => { x[0] = next.shift(); return x; }; }");
        async Task Flip(string result, params long[] next)
        {
            await page.Page.EvaluateAsync("x => { window.next = x; }", next);
            await page.Press(page.Locate("#coin-flip"));
            await Expect(page.Locate("#coin-result")).ToHaveTextAsync(result);
            await Expect(page.Locate("#coin")).ToHaveTextAsync(result);
        }
        await Flip("Tails", 7);
        await Flip("Heads", 8);
        await Flip("Heads", 8);

        async Task Roll(string result, params long[] next)
        {
            await page.Page.EvaluateAsync("x => { window.next = x; }", next);
            await page.Press(page.Locate("#dice-roll"));
            await Expect(page.Locate("#dice-result")).ToHaveTextAsync(result);
        }
        await Roll("6", 11);
        // 4294967292 is the last multiple of 6, so what is above it isn't used
        await Roll("3", 4294967292, 4294967295, 2);
        await page.Locate("#dice-count").FillAsync("3");
        _ = await page.Locate("#dice-sides").SelectOptionAsync("20");
        await Expect(page.Locate("#dice .die")).ToHaveTextAsync(["?", "?", "?"]);
        await Roll("1 + 20 + 5 = 26", 0, 19, 4);
        await Expect(page.Locate("#dice .die")).ToHaveTextAsync(["1", "20", "5"]);

        // Too many
        await page.Locate("#dice-count").FillAsync("11");
        await page.Press(page.Locate("#dice-roll"));
        await Expect(page.Locate("#dice-result")).ToHaveTextAsync("What will it be?");
        await page.Locate("#dice-count").FillAsync("10");
        await page.AssertFits();

        // Remembers the last ones that were rolled, and works with real numbers
        _ = await page.Page.ReloadAsync();
        await Expect(page.Locate("#dice-count")).ToHaveValueAsync("3");
        await Expect(page.Locate("#dice-sides")).ToHaveValueAsync("20");
        await page.Press(page.Locate("#dice-roll"));
        await Expect(page.Locate("#dice-result")).ToHaveTextAsync(new System.Text.RegularExpressions.Regex(@"^\d+ \+ \d+ \+ \d+ = \d+$"));
        Assert.Empty(page.Dialogs);
    }
}
