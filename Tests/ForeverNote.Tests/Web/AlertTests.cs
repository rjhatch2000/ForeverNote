using ForeverNote.Tests.Infrastructure;
using System.Net;
using System.Text.Json;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// What happens when a page asks for the alerts. Has its own app, because every page shows all alerts.
/// </summary>
public class AlertTests(OwnApp app) : IClassFixture<OwnApp>
{
    private static readonly DateTime _later = new(2090, 5, 6, 7, 8, 0, DateTimeKind.Utc);

    private async Task<JsonElement[]> Poll(string noteId)
    {
        using var json = JsonDocument.Parse(await app.Client.GetPage("/alerts/poll"));
        return json.RootElement.GetProperty("alerts").EnumerateArray().Where(x => x.GetProperty("noteId").GetString() == noteId).Select(x => x.Clone()).ToArray();
    }

    private Task Set(string id, string sql) => app.Database.Get<string>($"update note_alerts set {sql} where id = $1 returning id", id);

    [Fact]
    public async Task A_note_has_more_than_one()
    {
        var title = NewName();
        var id = await app.AddNote(title);
        var first = await app.AddAlert(id, _later, "Call <b>Sam</b>");
        var second = await app.AddAlert(id, _later.AddDays(1), "Second", "1w", 1);

        foreach (var page in new[] { await app.Client.GetPage($"/notes/note/{id}"), await app.Client.GetPage("/alerts") })
        {
            Assert.Contains("Call &lt;b&gt;Sam&lt;/b&gt;", page);
            Assert.Contains("Every week. Browser and email.", page);
        }
        Assert.Contains(title, await app.Client.GetPage("/alerts"));
        Assert.Empty(await Poll(id));

        // Only the one of which the time has come
        await Set(first, "next_on_utc = now() - interval '1 second'");
        var alert = Assert.Single(await Poll(id));
        Assert.Equal((first, title, "Call <b>Sam</b>"), (alert.GetProperty("id").GetString(), alert.GetProperty("title").GetString(), alert.GetProperty("message").GetString()));
        Assert.Null(await app.Database.Get<DateTime?>("select next_on_utc from note_alerts where id = $1", first));

        _ = await app.Client.Post($"/alerts/{second}/remove", []);
        Assert.Equal(1L, await app.Database.Get<long>("select count(*) from note_alerts where note_id = $1", id));
        _ = await app.Client.Post($"/alerts/{first}/dismiss", new() { ["ring"] = alert.GetProperty("ring").GetString()! });
        Assert.Empty(await Poll(id));
    }

    [Fact]
    public async Task A_repeating_one_goes_off_again()
    {
        var id = await app.AddNote(NewName());
        var alert = await app.AddAlert(id, _later, repeat: "1d");
        // It was missed for a few days, and goes off once
        await Set(alert, "start_on_utc = now() - interval '3 days 1 hour', next_on_utc = now() - interval '3 days 1 hour'");
        var first = Assert.Single(await Poll(id));
        Assert.True(await app.Database.Get<bool>("select next_on_utc between now() + interval '22 hours 50 minutes' and now() + interval '23 hours 10 minutes' from note_alerts where id = $1", alert));

        await Set(alert, "next_on_utc = now() - interval '1 second'");
        var second = Assert.Single(await Poll(id));
        Assert.NotEqual(first.GetProperty("ring").GetString(), second.GetProperty("ring").GetString());
        // A page that still has the first one doesn't dismiss the second
        _ = await app.Client.Post($"/alerts/{alert}/dismiss", new() { ["ring"] = first.GetProperty("ring").GetString()! });
        _ = Assert.Single(await Poll(id));
    }

    [Fact]
    public async Task Its_time_is_on_the_clock_of_the_browser()
    {
        var id = await app.AddNote(NewName());
        var alert = await app.AddAlert(id, new(2030, 7, 1, 9, 0, 0), repeat: "1m", timeZone: "Europe/Amsterdam");
        Assert.Equal(new DateTime(2030, 7, 1, 7, 0, 0), await app.Database.Get<DateTime>("select next_on_utc from note_alerts where id = $1", alert));

        // Another message, at the same time: it still counts from the first time
        await Set(alert, "start_on_utc = '2030-01-31 08:00Z'");
        using var same = await app.Client.Post("/alerts/save", new() { ["id"] = alert, ["noteId"] = id, ["time"] = "2030-07-01T09:00", ["timeZone"] = "Europe/Amsterdam", ["repeat"] = "1m", ["message"] = "new" });
        Assert.Equal("new2030-01-31", await app.Database.Get<string>("select message || to_char(start_on_utc, 'YYYY-MM-DD') from note_alerts where id = $1", alert));

        foreach (var (time, zone, repeat, delivery) in new[] { ("2020-01-01T09:00", "UTC", "", "0"), ("", "UTC", "", "0"), ("2030-01-01T09:00", "Nowhere", "", "0"), ("2030-01-01T09:00", "UTC", "5x", "0"), ("2030-01-01T09:00", "UTC", "", "9") })
        {
            using var wrong = await app.Client.Post("/alerts/save", new() { ["noteId"] = id, ["time"] = time, ["timeZone"] = zone, ["repeat"] = repeat, ["delivery"] = delivery });
            Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        }
        Assert.Equal(1L, await app.Database.Get<long>("select count(*) from note_alerts where note_id = $1", id));
    }

    [Fact]
    public async Task In_the_trash_it_waits()
    {
        var id = await app.AddNote(NewName());
        var alert = await app.AddAlert(id, _later);
        _ = await app.TrashNote(id);
        await Set(alert, "next_on_utc = now() - interval '1 second'");
        Assert.Empty(await Poll(id));
        Assert.DoesNotContain(alert, await app.Client.GetPage("/alerts"));
        using var add = await app.Client.Post("/alerts/save", new() { ["noteId"] = id, ["time"] = "2030-01-01T09:00", ["timeZone"] = "UTC" });
        Assert.Equal(HttpStatusCode.NotFound, add.StatusCode);

        _ = await app.Client.Post("/trash/Restore", new() { ["noteId"] = id });
        _ = Assert.Single(await Poll(id));

        _ = await app.TrashNote(id);
        _ = await app.Client.Post("/trash/DeleteForever", new() { ["noteId"] = id });
        Assert.Equal(0L, await app.Database.Get<long>("select count(*) from note_alerts where note_id = $1", id));
    }

    [Fact]
    public async Task Without_signing_in_there_is_nothing()
    {
        using var visitor = app.CreateClient();
        using var response = await visitor.Get("/alerts/poll");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    // One test, because each step changes the same settings
    [Fact]
    public async Task Email_settings()
    {
        using var server = new MailServer();
        async Task<string> Save(Dictionary<string, string> settings)
        {
            using var response = await app.Client.Post("/settings/email", settings);
            return response.StatusCode == HttpStatusCode.Redirect ? await app.Client.GetPage("/settings") : await response.Content.ReadAsStringAsync();
        }

        Assert.Contains("Saved.", await Save(server.GetSettings()));
        var stored = (await app.Database.Get<string>("select metadata from settings where name = 'emailsettings'"))!;
        Assert.DoesNotContain(MailServer.PASSWORD, stored);
        var page = await app.Client.GetPage("/settings");
        Assert.DoesNotContain(MailServer.PASSWORD, page);
        Assert.DoesNotContain(JsonDocument.Parse(stored).RootElement.GetProperty("ProtectedPassword").GetString()!, page);

        // The password that was saved stays, but isn't sent to another server
        Assert.Contains("Saved.", await Save(server.GetSettings(password: "")));
        _ = await app.Client.Post("/settings/email/test", []);
        Assert.Contains("The email was sent", await app.Client.GetPage("/settings"));
        Assert.Equal("me@example.com", Assert.Single(server.Messages).To.Mailboxes.Single().Address);
        foreach (var (name, value) in new[] { ("Host", "localhost"), ("Port", "2525"), ("To", "nobody"), ("Host", "smtp.example.com") })
            Assert.Contains("Not saved.", await Save(new(server.GetSettings(password: name == "To" ? MailServer.PASSWORD : "")) { [name] = value }));
        Assert.Contains("Without encryption", await Save(new(server.GetSettings()) { ["Host"] = "smtp.example.com" }));

        Assert.Contains("Saved.", await Save(server.GetSettings(password: "wrong")));
        _ = await app.Client.Post("/settings/email/test", []);
        Assert.Contains("accept the user name and password", await app.Client.GetPage("/settings"));
        _ = await Save(server.GetSettings());
        server.RefusesAddress = true;
        _ = await app.Client.Post("/settings/email/test", []);
        Assert.Contains("no such person", await app.Client.GetPage("/settings"));
        _ = Assert.Single(server.Messages);
    }
}

/// <summary>
/// Without a page: the app itself lets the alerts go off, and emails them
/// </summary>
public class AlertEmailTests(OwnAppWithAlerts app) : IClassFixture<OwnAppWithAlerts>
{
    // One test, because the waiting is the same for all of them
    [Fact]
    public async Task It_is_emailed_when_no_browser_showed_it()
    {
        using var server = new MailServer();
        _ = await app.Client.Post("/settings/email", server.GetSettings());
        var title = NewName("Déjà vu");
        var id = await app.AddNote(title, "the secret text");
        var soon = DateTime.UtcNow.AddSeconds(2);
        var notShown = await app.AddAlert(id, soon, "not shown", "1d");
        var shown = await app.AddAlert(id, soon, "shown");
        var both = await app.AddAlert(id, soon, "both", delivery: 1);
        var browser = await app.AddAlert(id, soon, "browser", delivery: 2);
        var email = await app.AddAlert(id, soon, "email", delivery: 3);

        // A page shows two of them
        await Task.Delay(2500, TestContext.Current.CancellationToken);
        using (var json = JsonDocument.Parse(await app.Client.GetPage("/alerts/poll")))
        {
            var alerts = json.RootElement.GetProperty("alerts").EnumerateArray().ToDictionary(x => x.GetProperty("id").GetString()!, x => x.GetProperty("ring").GetString()!);
            Assert.Equal(new[] { notShown, shown, both, browser }.Order(), alerts.Keys.Order());
            foreach (var x in new[] { shown, both })
                _ = await app.Client.Post($"/alerts/{x}/shown", new() { ["ring"] = alerts[x] });
        }

        await WaitFor(() => Task.FromResult(server.Messages.Count >= 3), seconds: 30);
        // Nothing comes after it
        await Task.Delay(11_000, TestContext.Current.CancellationToken);
        Assert.Equal(["both", "email", "not shown"], server.Messages.Select(x => x.TextBody!.Split('\r', '\n')[0]).Order());
        Assert.All(server.Messages, x => Assert.Equal($"Alert: {title}", x.Subject));
        Assert.All(server.Messages, x => Assert.DoesNotContain("secret", x.ToString()));
        Assert.Contains("(every day)", server.Messages.Single(x => x.TextBody!.StartsWith("not shown")).TextBody);
        Assert.Equal(3L, await app.Database.Get<long>("select count(*) from note_alerts where note_id = $1 and emailed_on_utc is not null and email_try_on_utc is null", id));

        // The mail server has a problem: a page shows that, and it is tried again
        server.RefusesAddress = true;
        var refused = await app.AddAlert(id, DateTime.UtcNow.AddSeconds(1), "refused", delivery: 3);
        await WaitFor(async () => await app.Database.Get<string>("select email_error from note_alerts where id = $1", refused) != null, seconds: 30);
        Assert.Contains("no such person", await app.Client.GetPage("/alerts/poll"));
        Assert.True(await app.Database.Get<bool>("select dont_send_before_date_utc > now() + interval '20 seconds' from queued_emails where source_id = $1", refused));
        server.RefusesAddress = false;
        _ = await app.Client.Post("/settings/emails/retry", []);
        await WaitFor(() => Task.FromResult(server.Messages.Count == 4), seconds: 30);
        await WaitFor(async () => await app.Database.Get<string>("select email_error from note_alerts where id = $1", refused) == null);

        // Someone sees it while the email waits
        server.RefusesAddress = true;
        var seen = await app.AddAlert(id, DateTime.UtcNow.AddSeconds(1), "seen");
        await WaitFor(async () => await app.Database.Get<string>("select email_error from note_alerts where id = $1", seen) != null, seconds: 30);
        var ring = await app.Database.Get<DateTime>("select rang_on_utc from note_alerts where id = $1", seen);
        _ = await app.Client.Post($"/alerts/{seen}/shown", new() { ["ring"] = $"{ring.Ticks}" });
        server.RefusesAddress = false;
        _ = await app.Client.Post("/settings/emails/retry", []);
        await WaitFor(async () => await app.Database.Get<long>("select count(*) from queued_emails where source_id = $1", seen) == 0);
        Assert.Equal(4, server.Messages.Count);
    }

    [Theory]
    [InlineData("other@example.org", "")]
    // The address in the settings can't be of both administrators
    [InlineData("second@example.org", "administrator")]
    public async Task Another_user_gets_it_at_the_own_address(string email, string roleId)
    {
        var title = $"of {email}";
        using var server = new MailServer();
        _ = await app.Client.Post("/settings/email", server.GetSettings());
        using var other = await app.AddUser(email);
        var id = (await app.Database.Get<string>("select id from users where email = $1", email))!;
        _ = await app.Client.Post("/settings/accounts/roles", new() { ["id"] = id, ["roleIds"] = roleId });
        using var created = await other.Post("/Notes/CreateNoteFromModal", new() { ["Title"] = title });
        var time = DateTime.UtcNow.AddSeconds(2).ToString("yyyy-MM-ddTHH:mm:ss");
        using var saved = await other.Post("/alerts/save", new()
        {
            ["noteId"] = created.Headers.Location!.ToString().Split('/').Last(), ["time"] = time, ["timeZone"] = "UTC", ["repeat"] = "", ["delivery"] = "3",
        });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        await WaitFor(() => Task.FromResult(server.Messages.Any(x => x.Subject == $"Alert: {title}")), seconds: 30);
        Assert.Equal(email, server.Messages.Single(x => x.Subject == $"Alert: {title}").To.Mailboxes.Single().Address);
        // The other tests have one administrator
        _ = await app.Client.Post("/settings/accounts/roles", new() { ["id"] = id });
    }
}
