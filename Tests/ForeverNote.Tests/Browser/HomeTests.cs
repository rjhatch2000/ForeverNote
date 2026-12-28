using ForeverNote.Tests.Infrastructure;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

/// <summary>
/// Has its own app, because there is one Home page
/// </summary>
public class HomeTests(OwnApp app, Infrastructure.Browser browser) : IClassFixture<OwnApp>
{
    // One test, because a scratchpad is there once
    [Fact]
    public async Task Scratchpad_pinned_and_recent()
    {
        var pinned = await app.AddNote(NewName("Pinned"));
        _ = await app.Client.Post("/Notes/SetPinned", new() { ["noteId"] = pinned, ["isPinned"] = "true" });
        var recent = await app.AddNote(NewName("Recent"));
        await using var page = await browser.Open(app, "/");
        await Expect(page.Locate("#import-hint")).ToHaveCountAsync(0);
        await page.Locate("button", "Start a Scratchpad").ClickAsync();

        await page.Editor.ClickAsync();
        await page.Page.Keyboard.TypeAsync("remember this");
        await page.WaitUntilSaved();
        // Two clicks don't make two
        _ = await app.Client.Post("/Home/CreateScratchpad", []);
        Assert.Equal(1L, await app.Database.Get<long>("select count(*) from notes where title = 'Scratchpad'"));

        _ = await page.Page.ReloadAsync();
        await Expect(page.Editor).ToHaveTextAsync("remember this");
        // Every note once
        await Expect(page.Locate("#home-pinned .card")).ToHaveCountAsync(1);
        await Expect(page.Locate($"#home-pinned [id='{pinned}']")).ToBeVisibleAsync();
        await Expect(page.Locate("#home-recent .card", "Scratchpad")).ToHaveCountAsync(0);
        await Expect(page.Locate($"#home-recent [id='{pinned}']")).ToHaveCountAsync(0);
        await Expect(page.Locate($"#home-recent [id='{recent}']")).ToBeVisibleAsync();

        // In the trash, there is none anymore
        _ = await app.TrashNote((await app.Database.Get<string>("select id from notes where title = 'Scratchpad'"))!);
        _ = await page.Page.ReloadAsync();
        await Expect(page.Locate("button", "Start a Scratchpad")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Sign_out()
    {
        using var client = await app.SignIn();
        await using var page = await browser.Open(app, "/tags", isSignedIn: false);
        await page.Page.Context.AddCookiesAsync(client.Cookies.Select(x => new Microsoft.Playwright.Cookie { Name = x.Name, Value = x.Value, Url = app.Address }));
        _ = await page.Page.GotoAsync("/tags");
        await page.Locate("[href*='logout' i], [action*='logout' i] button").First.ClickAsync();
        await Expect(page.Locate("input[type=password]")).ToBeVisibleAsync();

        _ = await page.Page.GotoAsync("/notes");
        await Expect(page.Locate("input[type=password]")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Add_a_note_from_the_menu_of_a_notebook()
    {
        var notebookId = await app.AddNotebook(NewName());
        var title = NewName();
        await using var page = await browser.Open(app, $"/notebooks/notebook/{notebookId}");

        var actions = page.Locate($".notebook-actions[data-notebook-id='{notebookId}']");
        await actions.Locator("> .btn").ClickAsync();
        await actions.Locator("[data-notebook-action=add-note]").ClickAsync();
        await page.Locate("#create-note-modal [name=Title]").FillAsync(title);
        await page.Locate("#create-note-modal button[type=submit]").ClickAsync();

        await Expect(page.Locate("#note-page-title")).ToHaveTextAsync(title);
        Assert.Equal(notebookId, await app.Database.Get<string>("select notebook_id from notes where title = $1", title));
    }
}
