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
    public async Task Projects_in_the_menu()
    {
        var id = await app.AddProject(NewName("Outer (9)"));
        var insideId = await app.AddProject(NewName("Inner"), new() { ["parentId"] = id });
        var title = NewName();
        _ = await app.AddTask(title, insideId);
        await using var page = await browser.Open(app, $"/projects/{insideId}");
        var item = page.Locate($"[data-menu-item='project-{id}']");
        var inside = page.Locate($"[data-menu-item='project-{insideId}']");
        await Expect(inside).ToBeVisibleAsync();

        // The counts follow, and the arrow stays
        await page.Press(page.Locate("#open-tasks .project-task", title).Locator("input"));
        await Expect(inside.Locator("> .nav-link .menu-count")).ToHaveTextAsync("(0)");
        await Expect(item.Locator("> .nav-link .menu-count")).ToHaveTextAsync("(0)");
        await Expect(item.Locator("> .nav-link")).ToHaveAttributeAsync("title", new Regex(@"Outer \(9\).* \(0\)$"));
        await Expect(item.Locator("> .nav-link .menu-toggle")).ToBeVisibleAsync();

        await inside.Locator(".menu-actions > .btn").ClickAsync();
        await inside.Locator(".menu-actions .dropdown-item", new() { HasText = "Add Subproject" }).ClickAsync();
        await Expect(page.Locate("#project-parent")).ToHaveValueAsync(insideId);
    }

    [Fact]
    public async Task A_long_project_in_the_menu_stays_on_one_line_with_its_count()
    {
        var name = NewName("Bulk Customer Deletion And Everything After It");
        var id = await app.AddProject(name);
        _ = await app.AddNotebook(NewName());
        await using var page = await browser.Open(app, $"/projects/{id}");
        var item = page.Locate($"[data-menu-item='project-{id}']");
        var link = item.Locator("> .nav-link");

        Assert.True(await link.Locator("p").EvaluateAsync<bool>("p => p.scrollWidth > p.clientWidth"), "the name is cut off");
        Assert.InRange((await link.BoundingBoxAsync())!.Height, 1, 45);
        await Expect(link).ToHaveAttributeAsync("title", $"{name} (0)");
        var count = (await link.Locator(".menu-count").BoundingBoxAsync())!;
        var actions = (await item.Locator(".menu-actions > .btn").BoundingBoxAsync())!;
        Assert.True(count.X + count.Width <= actions.X, "the count is next to the button");

        // "Find in menu" finds it by the part that is cut off
        await page.Locate("[data-lte-toggle=sidebar-search]").PressSequentiallyAsync("Everything After");
        await Expect(link).ToBeVisibleAsync();
        await Expect(page.Locate("[data-menu-item=Tags]")).ToBeHiddenAsync();
        await page.Locate("[data-lte-toggle=sidebar-search]").FillAsync("");
        await Expect(page.Locate("[data-menu-item=Tags]")).ToBeVisibleAsync();

        // The actions look like those of a notebook
        const string color = "x => getComputedStyle(x).color";
        foreach (var isDark in new[] { false, true })
        {
            _ = await page.Page.EvaluateAsync("isDark => { document.documentElement.dataset.bsTheme = isDark ? 'dark' : 'light'; }", isDark);
            Assert.Equal(await page.Locate(".notebook-actions .dropdown-item").First.EvaluateAsync<string>(color), await item.Locator(".menu-actions .dropdown-item").First.EvaluateAsync<string>(color));
        }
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

        await Expect(page.Locate(".app-content-header h2")).ToContainTextAsync(name);
        await Expect(page.Locate(".project-progress")).ToHaveTextAsync("No tasks yet");
        await Expect(page.Locate("#add-tasks textarea")).ToBeFocusedAsync();
    }
}
