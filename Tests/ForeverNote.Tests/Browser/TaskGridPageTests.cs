using ForeverNote.Tests.Infrastructure;
using Microsoft.Playwright;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

public class TaskGridPageTests(App app, Infrastructure.Browser browser)
{
    private static readonly Screen Desktop = new(1366, 768, false);

    private Task<T?> GetTask<T>(string id, string column) => app.Database.Get<T>($"select {column} from project_tasks where id = $1", id);

    private static ILocator Cell(TestPage page, string id, string field) => page.Locate($"#task-grid tr[data-task-id='{id}'] [data-field='{field}']");

    private async Task<(string ProjectId, string[] Ids)> AddTasks(params string[] titles)
    {
        var projectId = await app.AddProject(NewName());
        var ids = new List<string>();
        foreach (var title in titles)
        {
            // Other tests can have the same title
            _ = await app.AddTask(title, projectId);
            ids.Add((await app.Database.Get<string>("select id from project_tasks where title = $1 and project_id = $2", title, projectId))!);
        }
        return (projectId, ids.ToArray());
    }

    [Fact]
    public async Task Change_cells()
    {
        var (projectId, ids) = await AddTasks("one", "two");
        await using var page = await browser.Open(app, $"/tasks/grid?project={projectId}", Desktop);
        await page.AssertFits();
        // All columns
        await page.AssertInScreen(Cell(page, ids[0], "Reward"));

        // Enter saves, and goes down
        await Cell(page, ids[0], "Title").Locator("input").FillAsync("first");
        await page.Page.Keyboard.PressAsync("Enter");
        await Expect(Cell(page, ids[1], "Title").Locator("input")).ToBeFocusedAsync();
        await page.Page.Keyboard.TypeAsync("second");
        await page.Page.Keyboard.PressAsync("Tab");
        _ = await Cell(page, ids[0], "Priority").Locator("select").SelectOptionAsync("Now");
        await Cell(page, ids[0], "Due").Locator("input").FillAsync("2031-02-03");
        _ = await Cell(page, ids[0], "Repeat").Locator("select").SelectOptionAsync("w");
        await Cell(page, ids[0], "Repeat").Locator("input").FillAsync("3");
        await Cell(page, ids[1], "ToDo").Locator("input").CheckAsync();
        await WaitFor(async () =>
            await GetTask<string>(ids[0], "concat_ws('|', title, priority, due_on, repeat)") == "first|2|2031-02-03|3w" &&
            await GetTask<string>(ids[1], "concat_ws('|', title, is_to_do::text)") == "second|true");

        // The next date, and the line through the title
        await Cell(page, ids[0], "Done").Locator("input").CheckAsync();
        await Expect(Cell(page, ids[0], "Due").Locator("input")).ToHaveValueAsync("2031-02-24");
        await Expect(page.Locate($"#task-grid tr[data-task-id='{ids[0]}']")).ToHaveClassAsync("is-done");
        // A daily task has no date
        _ = await Cell(page, ids[1], "Repeat").Locator("select").SelectOptionAsync("on");
        await Expect(Cell(page, ids[1], "Due").Locator("input")).ToBeDisabledAsync();
        Assert.Empty(page.Dialogs);
    }

    [Fact]
    public async Task A_cell_goes_back_when_it_can_not_be_saved()
    {
        var (projectId, ids) = await AddTasks("one");
        await using var page = await browser.Open(app, $"/tasks/grid?project={projectId}", Desktop);
        var title = Cell(page, ids[0], "Title").Locator("input");

        await title.FillAsync("other");
        await page.Page.Keyboard.PressAsync("Escape");
        await Expect(title).ToHaveValueAsync("one");
        await title.FillAsync("");
        await page.Page.Keyboard.PressAsync("Tab");
        await Expect(title).ToHaveValueAsync("one");

        await page.Page.RouteAsync("**/tasks/grid/change", route => route.AbortAsync());
        _ = await Cell(page, ids[0], "Priority").Locator("select").SelectOptionAsync("Now");
        await Expect(Cell(page, ids[0], "Priority").Locator("select")).ToHaveValueAsync("None");
        Assert.Contains("could not be reached", Assert.Single(page.Dialogs));
        Assert.Equal("one|0", await GetTask<string>(ids[0], "concat_ws('|', title, priority)"));
    }

    [Fact]
    public async Task Typing_goes_on_while_another_cell_is_saved()
    {
        var (projectId, ids) = await AddTasks("one");
        await using var page = await browser.Open(app, $"/tasks/grid?project={projectId}", Desktop);
        var isAnswered = new TaskCompletionSource();
        await page.Page.RouteAsync("**/tasks/grid/change", async route =>
        {
            await isAnswered.Task;
            await route.ContinueAsync();
        });
        _ = await Cell(page, ids[0], "Priority").Locator("select").SelectOptionAsync("Now");
        await Cell(page, ids[0], "Title").Locator("input").FillAsync("half");
        isAnswered.SetResult();
        await Expect(page.Locate("#task-grid .is-saving")).ToHaveCountAsync(0);
        await Expect(Cell(page, ids[0], "Title").Locator("input")).ToHaveValueAsync("half");
        await page.Page.Keyboard.PressAsync("Tab");
        await WaitFor(async () => await GetTask<string>(ids[0], "title") == "half");
    }

    [Fact]
    public async Task A_cell_that_waits_to_be_saved_keeps_its_value()
    {
        var (projectId, ids) = await AddTasks("one");
        await using var page = await browser.Open(app, $"/tasks/grid?project={projectId}", Desktop);
        using var answers = new SemaphoreSlim(0);
        await page.Page.RouteAsync("**/tasks/grid/change", async route =>
        {
            await answers.WaitAsync();
            await route.ContinueAsync();
        });
        var (priority, repeat) = (Cell(page, ids[0], "Priority"), Cell(page, ids[0], "Repeat"));
        _ = await priority.Locator("select").SelectOptionAsync("Now");
        _ = await repeat.Locator("select").SelectOptionAsync("w");

        // The answer to the first change doesn't know of the second one
        _ = answers.Release();
        await Expect(page.Locate("#task-grid .is-saving")).ToHaveCountAsync(1);
        await Expect(repeat.Locator("select")).ToHaveValueAsync("w");
        await repeat.Locator("input").FillAsync("3", new() { Timeout = 2000 });
        await page.Page.Keyboard.PressAsync("Tab");
        _ = answers.Release(2);
        await WaitFor(async () => await GetTask<string>(ids[0], "concat_ws('|', priority, repeat)") == "2|3w");
        await Expect(page.Locate("#task-grid .is-saving")).ToHaveCountAsync(0);
        await Expect(repeat.Locator("input")).ToHaveValueAsync("3");
    }

    [Fact]
    public async Task Change_the_project_with_the_mouse_and_the_keyboard()
    {
        var (projectId, ids) = await AddTasks("one", "two");
        var other = NewName("zz");
        var otherId = await app.AddProject(other);
        await using var page = await browser.Open(app, $"/tasks/grid?project={projectId}", Desktop);
        ILocator Select(int i) => Cell(page, ids[i], "Project").Locator("select");

        await Expect(Select(0).Locator("option")).ToHaveCountAsync(1);
        await Select(0).ClickAsync();
        await page.Page.Keyboard.PressAsync("Escape");
        await Expect(Select(0)).ToHaveValueAsync(projectId);
        _ = await Select(0).SelectOptionAsync(otherId);
        await WaitFor(async () => await GetTask<string>(ids[0], "project_id") == otherId);

        await Select(1).FocusAsync();
        await page.Page.Keyboard.TypeAsync(other);
        await page.Page.Keyboard.PressAsync("Tab");
        await WaitFor(async () => await GetTask<string>(ids[1], "project_id") == otherId);
        await Expect(page.Locate("#task-grid .is-saving")).ToHaveCountAsync(0);

        // One that isn't in the row yet
        _ = await app.Client.Post("/tasks/grid/change", new() { ["ids"] = ids[1], ["field"] = "Project", ["value"] = "" });
        _ = await page.Page.ReloadAsync();
        await Expect(page.Locate("#task-grid tbody tr")).ToHaveCountAsync(0);
        _ = await page.Page.GotoAsync($"/tasks/grid?project={otherId}");
        await Expect(Select(0).Locator("option")).ToHaveTextAsync(other);
        await page.Locate("#grid-select-shown").ClickAsync();
        _ = await page.Locate("#grid-change-field").SelectOptionAsync("Project");
        _ = await page.Locate("#grid-change .grid-new-value[data-field=Project] select").SelectOptionAsync(projectId);
        await page.Locate("#grid-change [type=submit]").ClickAsync();
        await Expect(Select(0)).ToHaveValueAsync(projectId);
        await page.Locate("#grid-undo").ClickAsync();
        await Expect(Select(0)).ToHaveValueAsync(otherId);
        Assert.Empty(page.Dialogs);
    }

    [Fact]
    public async Task Change_the_selected_tasks_and_undo_it()
    {
        var (projectId, ids) = await AddTasks("one", "two", "three", "four");
        await using var page = await browser.Open(app, $"/tasks/grid?project={projectId}", Desktop);
        ILocator Box(int i) => page.Locate($"tr[data-task-id='{ids[i]}'] .grid-select");

        await Box(0).ClickAsync();
        await Box(2).ClickAsync(new() { Modifiers = [KeyboardModifier.Shift] });
        await Expect(page.Locate("#grid-selected")).ToContainTextAsync("3 selected");
        _ = await page.Locate("#grid-change-field").SelectOptionAsync("Priority");
        _ = await page.Locate("#grid-change .grid-new-value[data-field=Priority] select").SelectOptionAsync("Urgent");
        await page.Locate("#grid-change [type=submit]").ClickAsync();
        await Expect(page.Locate("#grid-message")).ToHaveTextAsync("3 tasks changed.");
        await Expect(Cell(page, ids[1], "Priority").Locator("select")).ToHaveValueAsync("Urgent");
        await Expect(Cell(page, ids[3], "Priority").Locator("select")).ToHaveValueAsync("None");

        await page.Locate("#grid-undo").ClickAsync();
        await Expect(page.Locate("#grid-message")).ToHaveTextAsync("3 tasks changed back.");
        await Expect(Cell(page, ids[1], "Priority").Locator("select")).ToHaveValueAsync("None");
        await Expect(page.Locate("#grid-undo")).ToBeHiddenAsync();

        await page.Locate("#grid-delete").ClickAsync();
        await Expect(page.Locate("#task-grid tbody tr")).ToHaveCountAsync(1);
        Assert.Contains("Move 3 tasks to the trash?", page.Dialogs);
        await Expect(page.Locate("#grid-change")).ToBeHiddenAsync();
        await page.Locate("#grid-undo").ClickAsync();
        await Expect(page.Locate("#task-grid tbody tr")).ToHaveCountAsync(4);
    }

    [Fact]
    public async Task Tag_the_selected_tasks()
    {
        var (projectId, ids) = await AddTasks("one", "two");
        await using var page = await browser.Open(app, $"/tasks/grid?project={projectId}", Desktop);
        ILocator Tags(int i) => Cell(page, ids[i], "Tags").Locator("input");
        await Tags(0).FillAsync("grid-x,#grid-y");
        await page.Page.Keyboard.PressAsync("Tab");
        await Expect(Tags(0)).ToHaveValueAsync("grid-x, grid-y");

        await page.Locate("#grid-select-shown").ClickAsync();
        _ = await page.Locate("#grid-change-field").SelectOptionAsync("AddTags");
        await page.Locate("#grid-change .grid-new-value[data-field=AddTags] input").FillAsync("grid-z");
        await page.Page.Keyboard.PressAsync("Enter");
        await Expect(Tags(0)).ToHaveValueAsync("grid-x, grid-y, grid-z");
        await Expect(Tags(1)).ToHaveValueAsync("grid-z");
        await page.Locate("#grid-undo").ClickAsync();
        await Expect(Tags(1)).ToHaveValueAsync("");
        Assert.Empty(page.Dialogs);
    }

    [Fact]
    public async Task Change_more_tasks_than_are_loaded()
    {
        var projectId = await app.AddProject(NewName());
        _ = await app.Client.Post("/projects/tasks/add", new() { ["projectId"] = projectId, ["titles"] = string.Join("\n", Enumerable.Range(1, 1200).Select(x => $"Task {x}")) });
        await using var page = await browser.Open(app, $"/tasks/grid?project={projectId}", Desktop);
        await Expect(page.Locate("#grid-count")).ToHaveTextAsync("1,200 tasks");
        var rows = page.Locate("#task-grid tbody tr");
        await Expect(rows).ToHaveCountAsync(100);

        await page.Locate("#grid-select-shown").ClickAsync();
        await page.Locate("#grid-select-all").ClickAsync();
        await Expect(page.Locate("#grid-selected")).ToContainTextAsync("1,200 selected");
        _ = await page.Locate("#grid-change-field").SelectOptionAsync("Repeat");
        _ = await page.Locate("#grid-change .grid-unit").SelectOptionAsync("d");
        await page.Locate("#grid-change .grid-count").FillAsync("5");
        await page.Locate("#grid-change [type=submit]").ClickAsync();
        await Expect(page.Locate("#grid-message")).ToHaveTextAsync("1,200 tasks changed.");
        Assert.Equal(1200L, await app.Database.Get<long>("select count(*) from project_tasks where project_id = $1 and repeat = '5d'", projectId));

        // The next ones load at the end, and are selected
        await page.Page.EvaluateAsync("scrollTo(0, document.body.scrollHeight)");
        // Drawing so many fields takes half a second, and much longer when other tests keep the computer busy
        await Expect(rows.Nth(150)).ToHaveClassAsync("is-selected", new() { Timeout = 30000 });
        await Expect(rows.Nth(150).Locator(".grid-title input")).ToHaveValueAsync("Task 151");
        await Expect(rows.Nth(150).Locator(".grid-count")).ToHaveValueAsync("5");
        // The bar stays in sight
        await page.AssertInScreen(page.Locate("#grid-undo"));
    }

    [Fact]
    public async Task Filter_on_a_phone()
    {
        var word = NewName("w").Replace(" ", "");
        var (projectId, ids) = await AddTasks(word, "other");
        _ = await app.AddTask(word);
        await using var page = await browser.Open(app, $"/projects/{projectId}", new Screen(390, 844, true));
        await page.Press(page.Locate("a[href^='/tasks/grid']"));
        await Expect(page.Locate("#task-grid tbody tr")).ToHaveCountAsync(2);
        await page.AssertFits();
        await page.Locate("#grid-filter [name=text]").FillAsync(word);
        await page.Page.Keyboard.PressAsync("Enter");
        await Expect(page.Locate("#task-grid tbody tr")).ToHaveCountAsync(1);
        await Expect(page.Locate("#grid-filter [name=project]")).ToHaveValueAsync(projectId);
        _ = await page.Locate("#grid-filter [name=project]").SelectOptionAsync("");
        await Expect(page.Locate("#task-grid tbody tr")).ToHaveCountAsync(2);
    }
}
