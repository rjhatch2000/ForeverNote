using ForeverNote.Tests.Infrastructure;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

public class ProjectPageTests(App app, Infrastructure.Browser browser)
{
    [Fact]
    public async Task Add_tasks_with_the_keyboard_and_check_one()
    {
        var id = await app.AddProject(NewName());
        await using var page = await browser.Open(app, $"/projects/{id}");
        var titles = page.Locate("#add-tasks textarea");

        await titles.FillAsync("one");
        await titles.PressAsync("Shift+Enter");
        await page.Page.Keyboard.TypeAsync("two");
        await titles.PressAsync("Enter");
        await Expect(page.Locate("#open-tasks .project-task")).ToHaveCountAsync(2);

        // Ready for the next one
        await Expect(titles).ToBeFocusedAsync();
        await page.Page.Keyboard.TypeAsync("three");
        await titles.PressAsync("Enter");
        await Expect(page.Locate("#open-tasks .project-task")).ToHaveCountAsync(3);

        var box = page.Locate(".project-task", "two").Locator("input");
        await page.Press(box);
        await Expect(page.Locate(".project-progress")).ToHaveTextAsync("1 of 3 done");
        await Expect(page.Locate(".progress-bar")).ToHaveAttributeAsync("style", new Regex("33%"));
        // A mistake is easy to undo
        await page.Press(box);
        await Expect(page.Locate(".project-progress")).ToHaveTextAsync("0 of 3 done");
        await page.Press(box);
        await Expect(page.Locate(".project-progress")).ToHaveTextAsync("1 of 3 done");

        _ = await page.Page.ReloadAsync();
        await Expect(page.Locate("#open-tasks .project-task")).ToHaveCountAsync(2);
        await page.Press(page.Locate("#done-tasks summary"));
        await Expect(page.Locate("#done-tasks .project-task", "two").Locator("input")).ToBeCheckedAsync();
    }

    [Fact]
    public async Task Enter_starts_another_line_on_a_phone()
    {
        var id = await app.AddProject(NewName());
        await using var page = await browser.Open(app, $"/projects/{id}", new Screen(390, 844, true));
        var titles = page.Locate("#add-tasks textarea");

        await titles.FillAsync("one");
        await titles.PressAsync("Enter");
        await page.Page.Keyboard.TypeAsync("two");
        await Expect(titles).ToHaveValueAsync("one\ntwo");
        await Expect(page.Locate("#add-tasks-hint")).ToBeHiddenAsync();
        await page.Press(page.Locate("#add-tasks [type=submit]"));

        await Expect(page.Locate("#open-tasks .project-task")).ToHaveCountAsync(2);
    }

    [Fact]
    public async Task Due_date_of_a_task()
    {
        var title = NewName();
        var id = await app.AddTask(title, await app.AddProject(NewName()));
        await using var page = await browser.Open(app, "/tasks");
        await page.Press(page.Locate(".task-project .project-task", title).Locator(".task-due"));
        await Expect(page.Locate(".due-picker")).ToBeVisibleAsync();
        await Expect(page.Locate(".due-picker select")).ToBeHiddenAsync();

        await page.Press(page.Locate(".due-picker button", "Tomorrow"));

        await Expect(page.Locate("#dated-tasks .project-task", title).Locator(".task-due")).ToHaveTextAsync("Tomorrow");
        Assert.NotNull(await app.Database.Get<string>("select due_on::text from project_tasks where id = $1", id));

        await page.Press(page.Locate("#dated-tasks .project-task", title).Locator(".task-due"));
        await page.Press(page.Locate(".due-picker button", "Today"));
        await Expect(page.Locate("#dated-tasks .project-task", title).Locator(".due-today")).ToHaveTextAsync("Today");
        _ = await page.Page.GotoAsync("/");
        await Expect(page.Locate("#due-tasks .project-task", title)).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Make_a_project_with_the_form()
    {
        var name = NewName();
        await using var page = await browser.Open(app, "/projects");
        await page.Press(page.Locate("a", "Add Project"));
        await page.Locate("#project-name").FillAsync(name);
        await page.Press(page.Locate("label[for=project-ongoing]"));
        await page.Press(page.Locate("#project-form [type=submit]"));

        await Expect(page.Locate(".content-header h2")).ToContainTextAsync(name);
        await Expect(page.Locate(".project-progress")).ToHaveTextAsync("No tasks yet");
        await Expect(page.Locate("#add-tasks textarea")).ToBeFocusedAsync();
    }
}
