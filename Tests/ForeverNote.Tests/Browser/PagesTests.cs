using ForeverNote.Tests.Infrastructure;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

public class PagesTests(App app, Infrastructure.Browser browser)
{
    [Fact]
    public async Task Edit_a_notebook_from_the_menu()
    {
        var id = await app.AddNotebook(NewName());
        var name = NewName("Renamed");
        await using var page = await browser.Open(app, $"/notebooks/notebook/{id}");

        var actions = page.Locate($".notebook-actions[data-notebook-id='{id}']");
        await actions.Locator("> .btn").ClickAsync();
        await actions.Locator("[data-notebook-action=edit]").ClickAsync();
        await page.Locate("#edit-notebook-modal [name=Name]").FillAsync(name);
        await page.Locate("#edit-notebook-modal button[type=submit]").ClickAsync();

        await Expect(page.Locate("h2").First).ToHaveTextAsync(name);
    }

    [Fact]
    public async Task The_star_on_a_card_pins_the_note()
    {
        var notebookId = await app.AddNotebook(NewName());
        var id = await app.AddNote(NewName(), notebookId: notebookId);
        await using var page = await browser.Open(app, $"/notebooks/notebook/{notebookId}");

        await page.Locate(".note-pin").First.ClickAsync();

        await WaitFor(() => app.GetNote<bool>(id, "show_on_home_page"));
        Assert.EndsWith($"/notebooks/notebook/{notebookId}", page.Page.Url);
    }

    [Fact]
    public async Task Dark_mode_is_remembered()
    {
        await using var page = await browser.Open(app, "/tags");
        await page.Locate("#theme-toggle").ClickAsync();
        await Expect(page.Locate("body")).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("dark-mode"));

        _ = await page.Page.ReloadAsync();
        await Expect(page.Locate("body")).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("dark-mode"));
    }
}
