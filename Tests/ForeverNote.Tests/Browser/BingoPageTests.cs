using ForeverNote.Tests.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

public class BingoPageTests(OwnApp app, Infrastructure.Browser browser) : IClassFixture<OwnApp>
{
    [Fact]
    public async Task Play_on_a_phone()
    {
        for (var i = 0; i < 24; i++)
            _ = await app.AddTask($"Something with a longer name {i}");
        _ = await app.Client.Post("/projects/tasks/add", new() { ["titles"] = "A walk", ["isReward"] = "true" });
        await using var page = await browser.Open(app, "/hat", new Screen(320, 568, true));
        await page.Press(page.Locate("a", "Bingo"));
        _ = await page.Locate("#bingo-size").SelectOptionAsync("5");
        await page.Press(page.Locate("#bingo-form [type=submit]"));
        await Expect(page.Locate("#bingo-card td")).ToHaveCountAsync(25);
        await page.AssertFits();
        await page.Press(page.Locate("button", "Draw a Task"));
        var position = await page.Locate(".bingo-call").InnerTextAsync();
        await Expect(page.Locate("#bingo-card .is-drawn small")).ToHaveTextAsync(position);
        await page.Press(page.Locate("button", "Done"));
        await Expect(page.Locate($"[data-position={position}]")).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("is-done"));
        // The free one too
        await Expect(page.Locate("#bingo-card .is-done")).ToHaveCountAsync(2);

        for (var i = 0; i < 5; i++)
        {
            var button = page.Locate($"[data-position={"BINGO"[i]}3] button[title=Done]");
            if (await button.CountAsync() > 0)
            {
                await page.Press(button);
                await Expect(page.Locate($"[data-position={"BINGO"[i]}3]")).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("is-done"));
            }
        }
        await Expect(page.Locate("#bingo-card .is-bingo")).ToHaveCountAsync(5);
        await page.Press(page.Locate("button", "Draw My Reward"));
        await Expect(page.Locate("#bingo-reward-title")).ToHaveTextAsync("A walk");
        await page.Press(page.Locate("button", "Take It"));
        await Expect(page.Locate("#bingo-taken")).ToContainTextAsync("A walk");
        await Expect(page.Locate("#bingo-form")).ToBeVisibleAsync();
        await page.Press(page.Locate("a[href='/print/bingo']"));
        await Expect(page.Locate(".print-bingo td")).ToHaveCountAsync(25);
        await page.AssertFits();
        Assert.Empty(page.Dialogs);
    }
}
