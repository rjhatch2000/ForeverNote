using ForeverNote.Tests.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

public class ReportPageTests(OwnApp app, Infrastructure.Browser browser) : IClassFixture<OwnApp>
{
    [Fact]
    public async Task Charts()
    {
        await using (var empty = await browser.Open(app, "/reports"))
            await Expect(empty.Locate("#no-counts")).ToBeVisibleAsync();

        await app.Database.Execute("""
            insert into usage_counts (id, day, user_id, notebooks, notes, projects, tasks, created_on_utc, updated_on_utc)
            select gen_random_uuid()::text, (now() at time zone 'utc')::date - x, (select id from users limit 1), 3, 1500 - x * 10, 0, 20 + x % 7, now(), now()
            from generate_series(0, 20) x
            """);
        foreach (var screen in new[] { Screen.Window, new Screen(360, 740, true) })
        {
            await using var page = await browser.Open(app, "/reports", screen);
            await Expect(page.Locate(".report-chart svg")).ToHaveCountAsync(5);
            await page.AssertFits();

            // Each day with the keyboard
            var chart = page.Locate("[data-chart=notes]");
            await Expect(chart.Locator(".report-tip")).ToBeHiddenAsync();
            await chart.Locator("svg").FocusAsync();
            await page.Page.Keyboard.PressAsync("ArrowLeft");
            await Expect(chart.Locator(".report-tip strong")).ToHaveTextAsync("1,490 notes");
            await page.Page.Keyboard.PressAsync("Home");
            await Expect(chart.Locator(".report-tip strong")).ToHaveTextAsync("1,300 notes");
            await page.AssertFits();

            // And with the mouse or a finger
            if (!screen.IsTouch)
            {
                var box = (await chart.Locator("svg").BoundingBoxAsync())!;
                await page.Page.Mouse.MoveAsync(box.X + box.Width - 2, box.Y + 50);
                await Expect(chart.Locator(".report-tip strong")).ToHaveTextAsync("1,500 notes");
            }
            await page.Locate("#report-accounts a", App.EMAIL).ClickAsync();
            await Expect(page.Locate("h2").First).ToHaveTextAsync(App.EMAIL);
            await Expect(page.Locate(".report-chart svg")).ToHaveCountAsync(4);
            await page.AssertFits();
        }
    }
}
