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
    public async Task Only_the_arrow_expands_a_notebook_in_the_menu()
    {
        var parentId = await app.AddNotebook(NewName());
        var insideId = await app.AddNotebook(NewName(), parentId);
        await using var page = await browser.Open(app, $"/notebooks/notebook/{parentId}");
        var item = page.Locate($"[data-menu-item='notebook-{parentId}']");
        var inside = page.Locate($"[data-menu-item='notebook-{insideId}']");
        await Expect(inside).ToBeVisibleAsync();

        // Its actions are in front of the menu, and leave it as it is
        await item.Locator("> .menu-actions > .btn").ClickAsync();
        await Expect(item.Locator("> .menu-actions > .dropdown-menu")).ToBeVisibleAsync();
        await page.Page.Keyboard.PressAsync("Escape");
        await Expect(item.Locator("> .menu-actions > .dropdown-menu")).ToBeHiddenAsync();
        await Expect(inside).ToBeVisibleAsync();

        await item.Locator("> .nav-link .menu-toggle").ClickAsync();
        await Expect(inside).ToBeHiddenAsync();
        Assert.EndsWith($"/notebooks/notebook/{parentId}", page.Page.Url);
        await item.Locator("> .nav-link .menu-toggle").ClickAsync();
        await Expect(inside).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Add_note_from_the_menu_starts_in_the_title()
    {
        var id = await app.AddNotebook(NewName());
        await using var page = await browser.Open(app, $"/notebooks/notebook/{id}");
        await page.Locate($"[data-menu-item='notebook-{id}'] > .menu-actions > .btn").ClickAsync();
        await page.Locate($"[data-menu-item='notebook-{id}'] [data-notebook-action=add-note]").ClickAsync();

        await Expect(page.Locate("#create-note-modal [name=Title]")).ToBeFocusedAsync();
        await page.Locate("#create-note-modal .btn-close").ClickAsync();
        await Expect(page.Locate("#create-note-modal")).ToBeHiddenAsync();
    }

    [Fact]
    public async Task The_menus_of_the_editor_work()
    {
        var id = await app.AddNote(NewName(), "some words");
        await using var page = await browser.Open(app, $"/notes/note/{id}");
        await page.Editor.ClickAsync();
        await page.Page.Keyboard.PressAsync("Control+A");

        await page.ClickToolbar("Style");
        await page.Locate(".note-toolbar .note-dropdown-menu:visible h2").ClickAsync();
        await Expect(page.Editor.Locator("h2")).ToHaveTextAsync("some words");

        await page.Page.Keyboard.PressAsync("Control+A");
        await page.ClickToolbar("Link");
        await Expect(page.Locate(".link-dialog .btn-close")).Not.ToBeFocusedAsync();
        await Expect(page.Locate(".link-dialog input:focus")).ToHaveCountAsync(1);
        await page.Locate(".link-dialog .note-link-url").FillAsync("https://example.com");
        await page.Locate(".link-dialog .note-link-btn").ClickAsync();
        await Expect(page.Editor.Locator("a")).ToHaveAttributeAsync("href", new System.Text.RegularExpressions.Regex("https://example.com"));
        await Expect(page.Locate(".link-dialog")).ToBeHiddenAsync();
        await page.WaitUntilSaved();
    }

    [Fact]
    public async Task Dark_mode_is_remembered()
    {
        await using var page = await browser.Open(app, "/tags");
        await page.Locate("#theme-toggle").ClickAsync();
        await Expect(page.Locate("html")).ToHaveAttributeAsync("data-bs-theme", "dark");

        _ = await page.Page.ReloadAsync();
        await Expect(page.Locate("html")).ToHaveAttributeAsync("data-bs-theme", "dark");
    }
}
