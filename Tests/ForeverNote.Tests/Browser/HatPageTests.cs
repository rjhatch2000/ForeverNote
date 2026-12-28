using ForeverNote.Tests.Infrastructure;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

public class HatPageTests(App app, Infrastructure.Browser browser)
{
    [Fact]
    public async Task Make_a_hat_and_do_a_task()
    {
        var project = NewName();
        var projectId = await app.AddProject(project);
        var title = NewName("water");
        var id = await app.AddTask(title, projectId);
        await using var page = await browser.Open(app, $"/projects/tasks/{id}", new Screen(390, 844, true), timeZone: "Asia/Tokyo");
        await page.Locate("#task-repeat-unit").SelectOptionAsync("d");
        await page.Press(page.Locate("#task-form [type=submit]"));
        await Expect(page.Locate(".project-task", title)).ToContainTextAsync("1 day");

        _ = await page.Page.GotoAsync("/hat/new");
        await page.Locate("#hat-name").FillAsync(NewName("hat"));
        await page.Press(page.Locate("#hat-form label", project));
        await page.Press(page.Locate("#hat-form [type=submit]"));
        await page.Press(page.Locate("button", "Draw a Task"));
        await Expect(page.Locate("#hat-task h3")).ToHaveTextAsync(title);
        await page.AssertFits();
        await page.Press(page.Locate("button", "Done"));

        await Expect(page.Locate("#hat-done")).ToContainTextAsync(title);
        await Expect(page.Locate("#hat-empty")).ToBeVisibleAsync();
        // At midnight there
        await Expect(page.Locate("#hat-resting")).ToContainTextAsync("12:00");
        Assert.Equal(15, await app.Database.Get<int>("select extract(hour from ready_on_utc at time zone 'UTC')::int from project_tasks where id = $1", id));

        await page.Press(page.Locate("button", "Undo"));
        await Expect(page.Locate("#hat-task h3")).ToHaveTextAsync(title);
    }
}
