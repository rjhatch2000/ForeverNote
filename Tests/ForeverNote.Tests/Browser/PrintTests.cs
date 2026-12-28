using ForeverNote.Tests.Infrastructure;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

public class PrintTests(OwnApp app, Infrastructure.Browser browser) : IClassFixture<OwnApp>
{
    [Fact]
    public async Task A_note()
    {
        var noteId = await app.AddNote("Paint", "before", tags: "home");
        _ = await app.SaveNote(noteId, "Paint", "<p>See <a href=\"https://example.org/how\">this page</a> or <a href=\"https://example.org/\">example.org</a></p><script>alert(1)</script>");
        _ = await app.AddTasksFromNote(noteId, "Buy brushes");
        await using var page = await browser.Open(app, $"/notes/note/{noteId}");
        // With what was typed just before
        await page.Editor.ClickAsync();
        await page.Page.Keyboard.PressAsync("Control+End");
        await page.Page.Keyboard.TypeAsync(" and more");
        await page.Press(page.Locate("#note-print"));
        await Expect(page.Locate("h1")).ToHaveTextAsync("Paint");
        await Expect(page.Locate(".note-body")).ToContainTextAsync("and more");
        await Expect(page.Locate(".print-about")).ToContainTextAsync("#home");
        await Expect(page.Locate(".has-address")).ToHaveTextAsync(["this page"]);

        await Expect(page.Locate(".print-tasks")).ToContainTextAsync("Buy brushes");
        await Expect(page.Locate("#print-bar label", "Images")).ToBeHiddenAsync();
        await page.Locate("#print-bar [data-part=tasks]").UncheckAsync();
        await Expect(page.Locate(".print-tasks")).ToBeHiddenAsync();
        // Remembered
        _ = await page.Page.ReloadAsync();
        await Expect(page.Locate(".print-tasks")).ToBeHiddenAsync();

        await page.Page.EvaluateAsync("() => { window.print = () => { window.isPrinted = true; }; }");
        await page.Press(page.Locate("#print-now"));
        Assert.True(await page.Page.EvaluateAsync<bool>("window.isPrinted"));
        await page.Page.EmulateMediaAsync(new() { Media = Microsoft.Playwright.Media.Print });
        await Expect(page.Locate("#print-bar")).ToBeHiddenAsync();
        await page.Page.EmulateMediaAsync(new() { Media = Microsoft.Playwright.Media.Screen });
        await page.Press(page.Locate("#print-back"));
        await Expect(page.Locate("#note-page-title")).ToHaveTextAsync("Paint");
        Assert.Empty(page.Dialogs);
    }

    [Fact]
    public async Task A_large_image_fits_on_the_paper()
    {
        var noteId = await app.AddNote(NewName());
        _ = await app.Client.PostFile($"/notes/images/{noteId}", "file", CreateImage(3000, 6000), "a.png");
        await using var page = await browser.Open(app, $"/print/note/{noteId}");
        await page.Page.EmulateMediaAsync(new() { Media = Microsoft.Playwright.Media.Print });
        await page.Page.WaitForFunctionAsync("document.querySelector('figure img').naturalWidth > 0");
        var size = await page.Page.EvaluateAsync<double[]>("() => { var x = document.querySelector('figure img').getBoundingClientRect(); return [x.width, x.height]; }");
        // 23 cm, and not squeezed
        Assert.InRange(size[1], 100, 870);
        Assert.Equal(2, size[1] / size[0], 0.02);

        _ = await app.TrashNote(noteId);
        _ = await page.Page.GotoAsync($"/print/note/{noteId}");
        Assert.EndsWith("/notes", page.Page.Url);
    }

    [Fact]
    public async Task A_project()
    {
        var projectId = await app.AddProject("Bedroom", new() { ["description"] = "In the spring" });
        var (open, done) = (await app.AddTask(NewName("open"), projectId, "Now", "XS"), await app.AddTask(NewName("done"), projectId));
        _ = await app.Client.Post("/projects/tasks/save", new() { ["id"] = open, ["description"] = "Two <colors>", ["dueOn"] = "2031-02-03", ["priority"] = "Now", ["projectId"] = projectId, ["isWaitingOn"] = "true", ["waitingFor"] = "Sam" });
        await app.SetTask(done, "setdone", "isDone", "true");
        await using var page = await browser.Open(app, $"/projects/{projectId}");
        await page.Press(page.Locate("a[href^='/print/']"));
        await Expect(page.Locate("main")).ToContainTextAsync("In the spring");
        var rows = page.Locate(".print-tasks tbody tr:visible");
        await Expect(rows).ToHaveCountAsync(1);
        await Expect(rows).ToContainTextAsync("Two <colors>");
        await Expect(rows).ToContainTextAsync("Waiting on Sam");
        await Expect(rows).ToContainTextAsync("Feb 3, 2031");
        await page.Locate("#print-bar label", "Done tasks").Locator("input").CheckAsync();
        await Expect(rows).ToHaveCountAsync(2);
        await page.Locate("#print-bar label", "Descriptions").Locator("input").UncheckAsync();
        await Expect(page.Locate("main")).Not.ToContainTextAsync("Two <colors>", new() { UseInnerText = true });
    }

    [Fact]
    public async Task The_tasks_of_the_grid()
    {
        var (one, two) = (NewName("one"), NewName("two"));
        _ = await app.AddTask(one, await app.AddProject("Attic"), "Urgent");
        _ = await app.AddTask(two, "", "Now");
        await using var page = await browser.Open(app, "/tasks/grid?priority=Urgent");
        await page.Press(page.Locate("#grid-print"));
        await Expect(page.Locate("h2")).ToHaveTextAsync(["Attic"]);
        await Expect(page.Locate("main")).Not.ToContainTextAsync(two);
        await page.Press(page.Locate("#print-back"));
        await Expect(page.Locate("#grid-filter [name=priority]")).ToHaveValueAsync("Urgent");
        // In one list, so with their projects
        _ = await page.Page.GotoAsync("/print/tasks?sort=Priority");
        await Expect(page.Locate("h2")).ToHaveCountAsync(0);
        await Expect(page.Locate("tr", one)).ToContainTextAsync("Attic");
    }

    [Fact]
    public async Task A_week_of_daily_tasks()
    {
        var (all, some) = (NewName("all"), NewName("some"));
        _ = await app.Client.Post("/projects/tasks/add", new() { ["titles"] = $"{all}\n{some}", ["isDaily"] = "true" });
        var ids = new[] { all, some }.Select(x => app.Database.Get<string>("select id from project_tasks where title = $1", x).Result!).ToArray();
        _ = await app.Client.Post("/projects/tasks/save", new() { ["id"] = ids[1], ["repeatUnit"] = "on", ["repeatCount"] = "1", ["days"] = "Monday" });
        await app.SetTask(ids[0], "setdone", "isDone", "true");
        await using var page = await browser.Open(app, "/tasks/daily", new Screen(390, 844, true));
        await page.Press(page.Locate("a[href='/print/daily']"));
        await Expect(page.Locate("tbody tr", all).Locator(".print-box")).ToHaveTextAsync(["\u2713", "", "", "", "", "", ""]);
        await Expect(page.Locate("tbody tr", some).Locator(".print-box")).ToHaveCountAsync(1);
        // In the column of that day
        var column = await page.Page.EvaluateAsync<string>("title => { var row = [...document.querySelectorAll('tbody tr')].find(x => x.textContent.includes(title)); return document.querySelectorAll('th')[row.querySelector('.print-box').closest('td').cellIndex].textContent; }", some);
        Assert.StartsWith("Mon", column);
        await page.AssertFits();
    }
}
