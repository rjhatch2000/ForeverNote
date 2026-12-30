using ForeverNote.Tests.Infrastructure;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

/// <summary>
/// Has its own app, because its first user isn't an administrator during the test
/// </summary>
public class LimitPageTests(OwnApp app, Infrastructure.Browser browser) : IClassFixture<OwnApp>
{
    [Fact]
    public async Task The_editor_tells_about_the_limit_and_saves_again_under_it()
    {
        var id = await app.AddHtmlNote(NewName(), "<p>start</p>");
        await using (var page = await browser.Open(app, "/settings/roles/user", new Screen(390, 844, true)))
        {
            await page.Locate("#max-Megabytes").FillAsync("1");
            await page.Locate("#max-Notes").FillAsync("1");
            await page.AssertFits();
            await page.Press(page.Locate("#role-form button[type=submit]"));
            await Expect(page.Locate("#roles .role-limits")).ToContainTextAsync("at most 1 notes, at most 1 megabytes");
        }
        await app.Database.Execute("update users set role_ids = '{}' where email = $1", App.EMAIL);
        await app.Database.Execute("update notes set body = '<p>' || repeat('x', 1048600) || '</p>', body_text = 'x' where id = $1", id);
        await using (var page = await browser.Open(app, $"/notes/note/{id}"))
        {
            await Expect(page.Locate("#size-warning")).ToContainTextAsync("your limit of 1 MB");
            await page.Page.EvaluateAsync("""
                var editable = document.querySelector('#note-form .note-editable');
                editable.innerHTML = '<p>' + 'y'.repeat(1048590) + '</p>';
                editable.dispatchEvent(new Event('input', { bubbles: true }));
                """);
            await Expect(page.Status).ToContainTextAsync("Not saved: You use more than your limit", new() { Timeout = 15000 });
            await page.AssertFits();
            await page.Page.EvaluateAsync("""
                editable.innerHTML = '<p>short</p>';
                editable.dispatchEvent(new Event('input', { bubbles: true }));
                """);
            await page.WaitUntilSaved();
            Assert.Equal("<p>short</p>", await app.GetNote<string>(id, "body"));

            // A form tells it on a page
            _ = await page.Page.GotoAsync("/settings");
            await Expect(page.Locate("#usage [data-limit=Notes]")).ToContainTextAsync("Full");
            await Expect(page.Locate("#size-warning")).ToHaveCountAsync(0);
        }

        // Also a program gets the reason
        var key = await app.AddKey(NewName());
        using var response = await Client.Api(app.Address, HttpMethod.Post, "/api/Note/CreateNote", key, new { Title = "more" });
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("Your limit is 1 note,", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }
}
