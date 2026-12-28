using ForeverNote.Tests.Infrastructure;
using Microsoft.Playwright;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

/// <summary>
/// Has its own app, because the plugin shows all alerts
/// </summary>
public class PluginAlertTests(OwnApp app) : IClassFixture<OwnApp>
{
    private Task<bool> IsShown(string id) => app.Database.Get<bool>("select shown_on_utc is not null from note_alerts where id = $1", id);

    // Like the one of the browser after half a minute
    private static Task Check(IPage options) => options.EvaluateAsync("() => chrome.alarms.create('now', { when: Date.now() })");

    private static Task<string[]> GetNotifications(IPage options) => options.EvaluateAsync<string[]>("async () => Object.keys(await chrome.notifications.getAll())");

    // One test, because it is one browser, and all of them show the same alerts
    [Fact]
    public async Task Show_open_and_dismiss()
    {
        var title = NewName("Tiles");
        var id = await app.AddNote(title);
        var keyName = NewName("Plugin");
        var key = await app.AddKey(keyName);
        await using var plugin = await Plugin.Start();
        await plugin.Connect(app, key);

        // The key can't see alerts, and the plugin says so
        var options = await plugin.OpenOptions();
        await Expect(options.Locator("#alerts-hint")).ToBeVisibleAsync();
        await Expect(options.Locator("#alerts")).ToBeCheckedAsync();
        var first = await app.AddAlert(id, DateTime.UtcNow.AddSeconds(1), "Call the shop");
        await Task.Delay(1500, TestContext.Current.CancellationToken);
        await Check(options);
        await Task.Delay(500, TestContext.Current.CancellationToken);
        Assert.Empty(await GetNotifications(options));
        var keyId = (await app.Database.Get<string>("select id from api_keys where name = $1", keyName))!;
        _ = await app.Client.Post("/settings/api-keys/alerts", new() { ["id"] = keyId, ["canSeeAlerts"] = "true" });
        _ = await options.ReloadAsync();
        await Expect(options.Locator("#alerts")).ToBeCheckedAsync();
        await Expect(options.Locator("#alerts-hint")).ToBeHiddenAsync();

        // It was shown, so it isn't emailed
        await Check(options);
        await WaitFor(() => IsShown(first));
        Assert.StartsWith($"{id}|{first}|", Assert.Single(await GetNotifications(options)));
        Assert.Null(await app.Database.Get<DateTime?>("select email_try_on_utc from note_alerts where id = $1", first));

        // Dismissed in ForeverNote
        _ = await app.Database.Get<string>("update note_alerts set is_ringing = false where id = $1 returning id", first);
        await Check(options);
        await WaitFor(async () => (await GetNotifications(options)).Length == 0);

        // The next one comes at its time, by itself
        var second = await app.AddAlert(id, DateTime.UtcNow.AddSeconds(4), "Second");
        await Check(options);
        await WaitFor(() => IsShown(second), seconds: 10);
        var notification = Assert.Single(await GetNotifications(options));
        await plugin.RunInBackground($"chrome.notifications.onClicked.dispatch('{notification}')");
        await WaitFor(() => Task.FromResult(plugin.Pages.Any(x => x.Url == $"{app.Address}/notes/note/{id}" || x.Url.Contains("/login", StringComparison.OrdinalIgnoreCase))));
        Assert.Empty(await GetNotifications(options));

        // That page is left to show the next one, but it isn't signed in here, so the plugin does it after all
        var third = await app.AddAlert(id, DateTime.UtcNow.AddSeconds(1), "Third");
        await Task.Delay(1500, TestContext.Current.CancellationToken);
        await Check(options);
        await WaitFor(() => options.EvaluateAsync<bool>("async () => (await chrome.storage.session.get('left')).left.length === 1"));
        Assert.False(await IsShown(third));
        await Check(options);
        await WaitFor(() => IsShown(third));
        notification = Assert.Single(await GetNotifications(options), x => x.Contains(third));
        await plugin.RunInBackground($"chrome.notifications.onButtonClicked.dispatch('{notification}', 0)");
        await WaitFor(async () => !await app.Database.Get<bool>("select is_ringing from note_alerts where id = $1", third));

        // Turned off
        await WaitFor(async () => (await options.EvaluateAsync<string[]>("async () => (await chrome.alarms.getAll()).map(x => x.name)")).Contains("check"));
        await options.Locator("#alerts").UncheckAsync();
        await WaitFor(async () => (await GetNotifications(options)).Length == 0);
        await WaitFor(() => options.EvaluateAsync<bool>("async () => (await chrome.alarms.getAll()).length === 0"));
    }
}
