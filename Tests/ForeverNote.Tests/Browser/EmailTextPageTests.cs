using ForeverNote.Tests.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

/// <summary>
/// Has its own app, because the texts of the emails are for everyone
/// </summary>
public class EmailTextPageTests(OwnApp app, Infrastructure.Browser browser) : IClassFixture<OwnApp>
{
    [Fact]
    public async Task From_text_to_html_and_back()
    {
        await using var page = await browser.Open(app, "/settings/email-texts/PasswordReset", new Screen(390, 844, true));
        page.Page.Dialog += (_, dialog) => _ = dialog.AcceptAsync();
        var editor = page.Locate("#email-text-form .note-editable");
        var text = page.Locate("#email-body");
        await Expect(text).ToBeVisibleAsync();
        await Expect(editor).ToHaveCountAsync(0);

        // The text stays, and the link works
        await page.Press(page.Locate("#email-is-html"));
        await Expect(editor).ToBeVisibleAsync();
        await Expect(text).ToBeHiddenAsync();
        await Expect(editor.Locator("a")).ToHaveAttributeAsync("href", "{Link}");
        await editor.EvaluateAsync("x => { x.innerHTML = '<p><b>Hello</b></p><p><a href=\"{Link}\">Open</a></p><p>end </p>'; x.dispatchEvent(new Event('input', { bubbles: true })); }");
        await editor.Locator("p").Last.ClickAsync();
        await page.Page.Keyboard.PressAsync("End");
        await page.Press(page.Locate("[data-placeholder='{Minutes}']"));
        await Expect(editor).ToContainTextAsync("{Minutes}");

        await page.Press(page.Locate("#email-preview-button"));
        await Expect(page.Locate("#email-preview-subject")).ToHaveTextAsync("A new password for Forever Note");
        var frame = page.Page.FrameLocator("#email-preview-html");
        await Expect(frame.Locator("b")).ToHaveTextAsync("Hello");
        await Expect(frame.Locator("a")).ToHaveAttributeAsync("href", "https://notes.example.com/reset-password/example");
        await page.AssertFits();

        await page.Press(page.Locate("#email-text-form button[type=submit]"));
        await Expect(page.Locate(".alert-success")).ToHaveTextAsync("Saved.");
        await Expect(editor.Locator("b")).ToHaveTextAsync("Hello");
        Assert.True(await app.Database.Get<bool>("select is_html and body like '%<b>Hello</b>%href=\"{Link}\"%{Minutes}%' from message_templates where kind = 2"));

        // Also from the HTML code
        await page.Press(page.Locate(".btn-codeview"));
        await page.Locate(".note-codable").FillAsync("<p><i>Code</i> <a href=\"{Link}\">Open</a></p>");
        await page.Press(page.Locate("#email-text-form button[type=submit]"));
        await Expect(editor.Locator("i")).ToHaveTextAsync("Code");

        await page.Press(page.Locate("#email-is-html"));
        await Expect(text).ToBeVisibleAsync();
        await Expect(text).ToHaveValueAsync("Code Open ({Link})");
        await page.Press(page.Locate("#email-text-form button[type=submit]"));
        await Expect(page.Locate(".alert-success")).ToHaveTextAsync("Saved.");
        await Expect(text).ToHaveValueAsync("Code Open ({Link})");
        Assert.True(await app.Database.Get<bool>("select not is_html from message_templates where kind = 2"));
    }

    [Fact]
    public async Task A_link_in_the_editor_can_go_to_the_placeholder()
    {
        await using var page = await browser.Open(app, "/settings/email-texts/Approved");
        await page.Press(page.Locate("#email-is-html"));
        var editor = page.Locate("#email-text-form .note-editable");
        await editor.EvaluateAsync("x => { x.innerHTML = '<p>x</p>'; }");
        await editor.ClickAsync();
        await page.ClickToolbar("Link");
        var dialog = page.Locate(".link-dialog.show");
        await dialog.Locator(".note-link-text").FillAsync("Sign in");
        await dialog.Locator(".note-link-url").FillAsync("{Link}");
        await dialog.Locator(".note-link-btn").ClickAsync();
        await Expect(editor.Locator("a")).ToHaveAttributeAsync("href", "{Link}");
        await page.Press(page.Locate("#email-text-form button[type=submit]"));
        await Expect(page.Locate(".alert-success")).ToHaveTextAsync("Saved.");
        await Expect(editor.Locator("a")).ToHaveTextAsync("Sign in");
    }
}
