using ForeverNote.Tests.Infrastructure;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

public class TaskImportPageTests(OwnApp app, Infrastructure.Browser browser) : IClassFixture<OwnApp>
{
    [Fact]
    public async Task Check_and_import_a_file_and_move_a_task()
    {
        var export = new HatExport();
        foreach (var title in new[] { "First", "Second" })
            _ = export.Add("TaskItem", new { Title = title, IsDailyTask = true });
        await using var page = await browser.Open(app, "/projects/import", new Screen(390, 844, true));

        await page.Locate("#import-file").SetInputFilesAsync(new Microsoft.Playwright.FilePayload { Name = "wrong.csv", MimeType = "text/csv", Buffer = [1, 2, 3] });
        await page.Press(page.Locate("#import-form [type=submit]"));
        await Expect(page.Locate("#import-result .import-error")).ToContainTextAsync("not an export");

        await page.Locate("#import-file").SetInputFilesAsync(new Microsoft.Playwright.FilePayload { Name = "Results.csv", MimeType = "text/csv", Buffer = export.Content });
        await Expect(page.Locate("#import-result")).ToBeEmptyAsync();
        await page.Press(page.Locate("#import-form [type=submit]"));
        await Expect(page.Locate("#import-result")).ToContainTextAsync("Add: 0 projects, 2 tasks");
        Assert.Equal(0L, await app.Database.Get<long>("select count(*) from project_tasks"));
        await page.AssertFits();
        await page.Press(page.Locate(".import-start"));
        await Expect(page.Locate("#import-result")).ToContainTextAsync("Import finished");

        _ = await page.Page.GotoAsync("/tasks/daily");
        var rows = page.Locate("#daily-tasks .task-text");
        await Expect(rows).ToHaveTextAsync(["First", "Second"]);
        await page.Press(page.Locate("#daily-tasks .project-task", "First").Locator(".task-move").Last);
        await Expect(rows).ToHaveTextAsync(["Second", "First"]);
        await page.AssertFits();
        _ = await page.Page.ReloadAsync();
        await Expect(rows).ToHaveTextAsync(["Second", "First"]);
    }
}
