using ForeverNote.Tests.Infrastructure;
using Microsoft.Playwright;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

public class BoardPageTests(OwnApp app, Infrastructure.Browser browser) : IClassFixture<OwnApp>
{
    [Fact]
    public async Task Drag_undo_and_filter()
    {
        var (paint, mow, call) = (NewName("paint"), NewName("mow"), NewName("call"));
        var houseId = await app.AddProject("House", new() { ["tags"] = "home" });
        var gardenId = await app.AddProject("Garden", new() { ["tags"] = "home, outside" });
        for (var i = 0; i < 8; i++)
            _ = await app.AddProject($"Other {i}");
        _ = await app.AddTask(paint, houseId);
        _ = await app.AddTask(mow, gardenId);
        var callId = await app.AddTask(call);
        await using var page = await browser.Open(app, "/tasks", new Screen(1366, 768, false));
        await page.Press(page.Locate("#task-tabs a", "Board"));
        ILocator Cards(string stage) => page.Locate($"[data-stage={stage}] .board-card");
        await Expect(Cards("Later")).ToHaveCountAsync(3);
        await page.AssertFits();

        await Cards("Later").Filter(new() { HasText = call }).DragToAsync(page.Locate("[data-stage=Doing]"));
        await Expect(page.Locate("#board-message")).ToContainTextAsync("Moved to Doing.");
        await Expect(Cards("Doing")).ToContainTextAsync([call]);
        await Expect(Cards("Later")).ToHaveCountAsync(2);
        Assert.True(await app.Database.Get<bool>("select started_on_utc is not null from project_tasks where id = $1", callId));
        await page.Press(page.Locate("#board-message button"));
        await Expect(Cards("Doing")).ToHaveCountAsync(0);
        await Expect(Cards("Later")).ToHaveCountAsync(3);

        // Two projects, one after the other: the menu stays open
        await page.Press(page.Locate("#board-projects"));
        await page.Locate(".board-choices.show input[type=search]").FillAsync("gar");
        await Expect(page.Locate(".board-choices.show .dropdown-item:visible")).ToHaveCountAsync(1);
        await page.Press(page.Locate(".board-choices.show .dropdown-item", "Garden"));
        await Expect(Cards("Later")).ToContainTextAsync([mow]);
        await page.Locate(".board-choices.show input[type=search]").FillAsync("");
        await page.Press(page.Locate(".board-choices.show .dropdown-item", "House"));
        await Expect(Cards("Later")).ToHaveCountAsync(2);
        await page.Page.Keyboard.PressAsync("Escape");
        await page.Press(page.Locate("#board-tags"));
        await page.Press(page.Locate(".board-choices.show .dropdown-item", "outside"));
        await Expect(Cards("Later")).ToContainTextAsync([mow]);
        await Expect(page.Locate("#board-chosen a")).ToHaveCountAsync(4);

        // Also after coming back
        _ = await page.Page.GotoAsync("/tasks/board");
        await Expect(Cards("Later")).ToContainTextAsync([mow]);
        await page.Press(page.Locate("#board-chosen a", "outside"));
        await Expect(Cards("Later")).ToHaveCountAsync(2);
        await page.Press(page.Locate("#board-chosen a", "Clear"));
        await Expect(Cards("Later")).ToHaveCountAsync(3);
        await page.Press(page.Locate(".board-card a", "House"));
        await Expect(Cards("Later")).ToContainTextAsync([paint]);
        Assert.Empty(page.Dialogs);
    }

    [Fact]
    public async Task Add_tasks_to_a_column()
    {
        var projectId = await app.AddProject("Kitchen");
        var otherId = await app.AddProject("Hall", new() { ["tags"] = "upstairs" });
        await using var page = await browser.Open(app, $"/tasks/board?filter=true&project={projectId}", new Screen(1366, 768, false));
        ILocator Cards(string stage) => page.Locate($"[data-stage={stage}] .board-card[data-task-id]");
        var titles = page.Locate("#board-add textarea");
        await Expect(page.Locate("[data-stage=Done] .board-add-open")).ToHaveCountAsync(0);
        await page.Press(page.Locate("[data-stage=ToDo] .board-add-open"));
        await Expect(page.Locate("#board-add select")).ToBeHiddenAsync();
        await titles.FillAsync("tiles");
        await page.Page.Keyboard.PressAsync("Enter");
        await Expect(Cards("ToDo")).ToContainTextAsync(["tiles"]);
        // Ready for the next one
        await Expect(titles).ToBeFocusedAsync();
        await Expect(titles).ToHaveValueAsync("");

        // Another filter doesn't lose what was typed
        await titles.FillAsync("lamp");
        await page.Press(page.Locate("#board-projects"));
        await page.Press(page.Locate(".board-choices.show .dropdown-item", "Hall"));
        await Expect(page.Locate("#board-add select option")).ToHaveCountAsync(2);
        await Expect(titles).ToHaveValueAsync("lamp");
        _ = await page.Locate("#board-add select").SelectOptionAsync(otherId);
        await page.Press(page.Locate("#board-add [type=submit]"));
        await Expect(Cards("ToDo")).ToHaveCountAsync(2);
        await Expect(page.Locate("#board-add select")).ToHaveValueAsync(otherId);

        // The next one is typed while this one is saved
        var isAnswered = new TaskCompletionSource();
        await page.Page.RouteAsync("**/tasks/board/add", async route =>
        {
            await isAnswered.Task;
            await route.ContinueAsync();
        });
        await titles.FillAsync("door");
        await titles.PressAsync("Enter");
        await page.Page.Keyboard.TypeAsync(" next");
        isAnswered.SetResult();
        await Expect(Cards("ToDo")).ToHaveCountAsync(3);
        await Expect(titles).ToHaveValueAsync(" next");

        // With the tag of the filter
        _ = await page.Page.GotoAsync("/tasks/board?filter=true&tag=upstairs");
        await page.Press(page.Locate("[data-stage=Doing] .board-add-open"));
        await titles.FillAsync("stairs");
        await page.Page.Keyboard.PressAsync("Enter");
        await Expect(Cards("Doing")).ToContainTextAsync(["stairs"]);
        await Expect(page.Locate("#board-message")).ToContainTextAsync("Added with the tag upstairs.");
        await titles.PressAsync("Escape");
        await Expect(titles).ToBeHiddenAsync();
        await page.AssertFits();
        Assert.Empty(page.Dialogs);
    }

    [Fact]
    public async Task On_a_phone()
    {
        var projectId = await app.AddProject("Long");
        _ = await app.Client.Post("/projects/tasks/add", new() { ["titles"] = string.Join('\n', Enumerable.Range(1, 23).Select(x => $"item {x:00}")), ["projectId"] = projectId });
        await using var page = await browser.Open(app, $"/tasks/board?filter=true&project={projectId}", new Screen(390, 844, true));
        await page.AssertFits();
        var later = page.Locate("[data-stage=Later] .board-card:visible");
        await Expect(later).ToHaveCountAsync(20);
        await page.Press(page.Locate(".board-show-more"));
        await Expect(later).ToHaveCountAsync(23);

        await later.Filter(new() { HasText = "item 22" }).Locator("select").SelectOptionAsync("ToDo");
        await Expect(page.Locate("[data-stage=ToDo] .board-card")).ToContainTextAsync(["item 22"]);
        await Expect(page.Locate("[data-stage=ToDo] select")).ToBeFocusedAsync();
        // The column is still shown whole
        await Expect(later).ToHaveCountAsync(22);
        await page.AssertFits();
        await page.AssertInScreen(page.Locate("#board-message .alert"));
        Assert.Empty(page.Dialogs);
    }
}
