using ForeverNote.Tests.Infrastructure;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

/// <summary>
/// Has its own app, because every page shows all alerts
/// </summary>
public class AlertPageTests(OwnApp app, Infrastructure.Browser browser) : IClassFixture<OwnApp>
{
    /// <summary>Notes down the notifications, because a browser without a window doesn't show them</summary>
    private const string NOTIFICATION = """
        window.shown = []; window.asked = 0;
        window.Notification = class {
            static permission = localStorage.permission || 'default';
            static async requestPermission() { window.asked++; return this.permission = localStorage.permission = 'granted'; }
            constructor(title, options) { window.shown.push(title + '|' + options.body); setTimeout(() => this.onshow && this.onshow()); }
            close() { window.shown.push('closed'); }
        };
        """;

    private Task<bool> IsShown(string noteId) => app.Database.Get<bool>("select shown_on_utc is not null from note_alerts where note_id = $1", noteId);

    [Fact]
    public async Task Add_see_and_dismiss()
    {
        var title = NewName("<i>Tiles</i>");
        var id = await app.AddNote(title);
        await using var page = await browser.Open(app, "/tags", timeZone: "Asia/Tokyo");
        await page.Page.Context.AddInitScriptAsync(NOTIFICATION);
        _ = await page.Page.GotoAsync($"/notes/note/{id}");

        await page.Locate(".alert-add").ClickAsync();
        await page.Locate("#alert-time").FillAsync("2031-02-03T09:00");
        await page.Locate("#alert-message").FillAsync("Call the shop");
        await page.Locate("#alert-repeat").SelectOptionAsync("1w");
        await page.Locate("#alert-form [type=submit]").ClickAsync();
        await Expect(page.Locate(".note-alert")).ToContainTextAsync(new Regex("Feb 3, 2031.*9:00.*Call the shop.*Every week", RegexOptions.Singleline));
        Assert.Equal(1, await page.Page.EvaluateAsync<int>("window.asked"));
        Assert.Equal(new DateTime(2031, 2, 3, 0, 0, 0), await app.Database.Get<DateTime>("select next_on_utc from note_alerts where note_id = $1", id));

        // The window has what was saved
        await page.Locate(".alert-edit").ClickAsync();
        await Expect(page.Locate("#alert-time")).ToHaveValueAsync("2031-02-03T09:00");
        await Expect(page.Locate("#alert-repeat")).ToHaveValueAsync("1w");
        await page.Locate("#alert-time").FillAsync("2001-02-03T09:00");
        await page.Locate("#alert-form [type=submit]").ClickAsync();
        await Expect(page.Locate("#alert-error")).ToHaveTextAsync("This time has already passed.");
        await page.Locate("#alert-form [data-bs-dismiss=modal]").First.ClickAsync();
        await Expect(page.Locate("#alert-modal")).ToBeHiddenAsync();

        // Two pages; the time comes while they are open, without anyone doing something
        var other = await page.Page.Context.NewPageAsync();
        _ = await other.GotoAsync("/tags");
        _ = await app.Database.Get<string>("update note_alerts set next_on_utc = now() + interval '2 seconds', start_on_utc = now() + interval '2 seconds' where note_id = $1 returning id", id);
        await page.Page.EvaluateAsync("noteAlerts.check()");
        await Expect(page.Locate("#alerts .card")).ToContainTextAsync("Call the shop");
        await Expect(page.Locate("#alerts a")).ToHaveTextAsync(title);
        await page.Page.WaitForFunctionAsync("window.shown.length > 0");
        Assert.Equal($"{title}|Call the shop", await page.Page.EvaluateAsync<string>("window.shown.join()"));
        await WaitFor(() => IsShown(id));

        // Dismissed in one page is dismissed in the other
        await other.EvaluateAsync("noteAlerts.check()");
        await other.Locator(".alert-dismiss").ClickAsync();
        await Expect(other.Locator("#alerts .card")).ToHaveCountAsync(0);
        await page.Page.EvaluateAsync("noteAlerts.check()");
        await Expect(page.Locate("#alerts .card")).ToHaveCountAsync(0);
        Assert.EndsWith(",closed", await page.Page.EvaluateAsync<string>("window.shown.join()"));

        _ = await page.Page.GotoAsync("/alerts");
        await page.Locate(".note-alert .alert-remove").ClickAsync();
        await Expect(page.Locate(".note-alert")).ToHaveCountAsync(0);
        Assert.Equal(0L, await app.Database.Get<long>("select count(*) from note_alerts where note_id = $1", id));
    }

    [Fact]
    public async Task A_page_in_the_background_only_counts_with_a_notification()
    {
        var id = await app.AddNote(NewName());
        await using var page = await browser.Open(app, "/tags");
        const string HIDDEN = "Object.defineProperty(document, 'visibilityState', { get: () => window.isLookedAt ? 'visible' : 'hidden' });";
        await page.Page.Context.AddInitScriptAsync(NOTIFICATION + HIDDEN);
        // Only now: the page that was opened first can be seen, and would show it on a slow computer
        _ = await app.AddAlert(id, DateTime.UtcNow.AddSeconds(2));
        _ = await page.Page.ReloadAsync();

        // Nobody saw it, so an email is still needed
        await Expect(page.Locate("#alerts .card")).ToHaveCountAsync(1);
        await Task.Delay(500, TestContext.Current.CancellationToken);
        Assert.False(await IsShown(id));

        await page.Page.EvaluateAsync("() => { window.isLookedAt = true; document.dispatchEvent(new Event('visibilitychange')); }");
        await WaitFor(() => IsShown(id));

        // With permission it does count
        _ = await app.Database.Get<string>("update note_alerts set shown_on_utc = null where note_id = $1 returning id", id);
        await page.Page.EvaluateAsync("localStorage.permission = 'granted'");
        _ = await page.Page.ReloadAsync();
        await WaitFor(() => IsShown(id));
        _ = await app.Client.Post($"/alerts/{await app.Database.Get<string>("select id from note_alerts where note_id = $1", id)}/remove", []);
    }
}
