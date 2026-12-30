using ForeverNote.Tests.Infrastructure;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

public class DailyTaskPageTests(OwnApp app, Infrastructure.Browser browser) : IClassFixture<OwnApp>
{
    [Fact]
    public async Task Check_a_daily_task_on_the_Home_page()
    {
        var title = NewName("stretch");
        var id = await app.AddTask(title);
        _ = await app.AddTask(NewName(), "");
        await using var page = await browser.Open(app, $"/projects/tasks/{id}", new Screen(390, 844, true));
        await Expect(page.Locate("#task-days")).ToBeHiddenAsync();
        await page.Locate("#task-repeat-unit").SelectOptionAsync("on");
        await Expect(page.Locate("#task-repeat-count")).ToBeHiddenAsync();
        await Expect(page.Locate("#task-due")).ToBeDisabledAsync();
        await Expect(page.Locate("#task-days")).ToBeVisibleAsync();
        await page.AssertFits();
        await page.Press(page.Locate("#task-form [type=submit]"));
        await Expect(page.Locate("#daily-tasks")).ToContainTextAsync("0 of 1 done");

        _ = await page.Page.GotoAsync("/");
        await page.AssertFits();
        await page.Locate("#daily-tasks .project-task", title).Locator("input").CheckAsync();
        await Expect(page.Locate("#daily-tasks")).ToContainTextAsync("1 of 1 done");
        _ = await page.Page.ReloadAsync();
        await Expect(page.Locate("#daily-tasks .project-task", title).Locator("input")).ToBeCheckedAsync();
    }

    [Fact]
    public async Task Which_day_it_is_depends_on_the_browser()
    {
        // It is always a day later there than in Pago Pago
        var day = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Pacific/Kiritimati")).DayOfWeek;
        var title = NewName();
        var id = await app.AddTask(title);
        _ = await app.Client.Post("/projects/tasks/save", new() { ["id"] = id, ["repeatCount"] = "1", ["repeatUnit"] = "on", ["days"] = day.ToString() });

        foreach (var (timeZone, list) in new[] { ("Pacific/Kiritimati", "#daily-tasks"), ("Pacific/Pago_Pago", "#other-daily-tasks") })
        {
            await using var page = await browser.Open(app, "/tags", new Screen(1366, 768, false), timeZone: timeZone);
            _ = await page.Page.GotoAsync("/tasks/daily");
            await Expect(page.Locate($"{list} .project-task", title)).ToBeVisibleAsync();
        }
        // The other tests count the tasks of today
        _ = await app.Client.Post("/projects/tasks/delete", new() { ["id"] = id });
    }

    [Fact]
    public async Task A_page_that_is_open_the_next_day_loads_again()
    {
        _ = await app.AddTask(NewName());
        await using var page = await browser.Open(app, "/tasks", new Screen(1366, 768, false));
        async Task ComeBackTomorrow()
        {
            _ = await page.Page.EvaluateAsync("""
                window.isOld = true;
                var RealDate = Date;
                Date = class extends RealDate { constructor(...x) { super(...(x.length ? x : [RealDate.now() + 864e5])); } };
                document.dispatchEvent(new Event('visibilitychange'));
                """);
        }

        // Not when that would lose something
        await page.Locate("#add-tasks textarea").FillAsync("typed");
        await ComeBackTomorrow();
        await page.Page.WaitForTimeoutAsync(500);
        Assert.True(await page.Page.EvaluateAsync<bool>("window.isOld === true"));

        await page.Locate("#add-tasks textarea").FillAsync("");
        _ = await page.Page.EvaluateAsync("document.dispatchEvent(new Event('visibilitychange'))");
        _ = await page.Page.WaitForFunctionAsync("window.isOld === undefined");
    }

    [Fact]
    public async Task Stop_waiting()
    {
        var title = NewName("paint");
        var id = await app.AddTask(title);
        await using var page = await browser.Open(app, $"/projects/tasks/{id}", new Screen(390, 844, true));
        await Expect(page.Locate("#task-waiting-for")).ToBeHiddenAsync();
        await page.Press(page.Locate("label[for=task-waiting]"));
        await page.Locate("#task-waiting-for").FillAsync("The shop");
        await page.Press(page.Locate("#task-form [type=submit]"));
        await Expect(page.Page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/tasks$"));

        _ = await page.Page.GotoAsync("/");
        var row = page.Locate("#waiting-tasks .project-task", title);
        await Expect(row).ToContainTextAsync("Waiting on The shop since");
        await page.AssertFits();
        await page.Press(row.Locator(".task-stop-waiting"));
        await Expect(row).ToHaveCountAsync(0);
    }
}
