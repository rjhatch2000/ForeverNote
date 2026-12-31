using ForeverNote.Tests.Infrastructure;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// Accounts that nobody uses get emails, and are deleted in the end
/// </summary>
public class InactiveAccountTests(OwnAppWithTasks app) : IClassFixture<OwnAppWithTasks>
{
    private const string ADDRESS = "https://notes.example.com";
    private const string TASK = "from schedule_tasks where type like '%InactiveAccounts%'";

    private async Task<(Client Client, string Email, string Id)> Add()
    {
        var email = $"{NewName("i").Replace(" ", "")}@example.com";
        var client = await app.AddUser(email);
        return (client, email, (await app.Database.Get<string>("select id from users where email = $1", email))!);
    }

    private async Task SetUpEmail(MailServer server)
    {
        _ = await app.Client.Post("/settings/email", server.GetSettings());
        _ = await app.Client.Post("/settings/accounts/registration", new() { ["Mode"] = "Closed", ["Address"] = ADDRESS });
        _ = await Save("true", "3", "7");
    }

    private async Task<HttpStatusCode> Save(string isEnabled, string inactive, string delete)
    {
        using var response = await app.Client.Post("/settings/accounts/inactivity", new() { ["IsEnabled"] = isEnabled, ["InactiveMonths"] = inactive, ["DeleteMonths"] = delete });
        return response.StatusCode;
    }

    private async Task RunTask(bool wasOff = false)
    {
        // It also runs by itself after the start
        await WaitFor(() => app.Database.Get<bool>($"select exists (select 1 {TASK} and last_success_utc is not null)"), seconds: 30);
        if (wasOff)
            await app.Database.Execute($"update schedule_tasks set last_success_utc = now() - interval '4 days' where id = (select id {TASK})");
        var before = await app.Database.Get<DateTime>($"select last_success_utc {TASK}");
        _ = await app.Client.Post("/scheduletasks/run", new() { ["taskId"] = (await app.Database.Get<string>($"select id {TASK}"))! });
        await WaitFor(async () => await app.Database.Get<DateTime>($"select last_success_utc {TASK}") > before, seconds: 20);
        // The emails go out after it
        await WaitFor(() => app.Database.Get<bool>("select not exists (select 1 from queued_emails where kind = 7 and sent_on_utc is null and failed_on_utc is null and last_error is null)"), seconds: 20);
        await Task.Delay(200, TestContext.Current.CancellationToken);
    }

    /// <param name="lastUsed">How long ago, like "4 months"</param>
    private Task SetUnused(string id, string lastUsed) =>
        app.Database.Execute("update users set last_activity_date_utc = now() - $2::text::interval where id = $1", id, lastUsed);

    private Task SetEmailed(string id, int daysAgo, int deletedDaysAgo) =>
        app.Database.Execute("update users set inactivity_emailed_on_utc = now() - $2 * interval '1 day', inactivity_delete_on_utc = now() - $3 * interval '1 day' where id = $1", id, daysAgo, deletedDaysAgo);

    private Task<bool> Is(string id, string condition) => app.Database.Get<bool>($"select exists (select 1 from users where id = $1 and {condition})", id);

    private static int Count(MailServer server, string email) => server.Messages.Count(x => IsAbout(x, email));

    // Not the invitation
    private static bool IsAbout(MimeKit.MimeMessage message, string email) => message.To.Mailboxes.Single().Address == email && message.Subject!.Contains("will be deleted");

    [Fact]
    public async Task Emails_every_two_weeks_and_then_deletes()
    {
        using var server = new MailServer();
        await SetUpEmail(server);
        var (client, email, id) = await Add();
        var active = await Add();
        using (var created = await client.Post("/Notes/CreateNoteFromModal", new() { ["Title"] = "note", ["Body"] = "text" }))
            Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);

        await SetUnused(active.Id, "2 months 20 days");
        await SetUnused(id, "3 months 1 day");
        await RunTask();
        await RunTask();
        Assert.Equal(1, Count(server, email));
        Assert.Equal(0, Count(server, active.Email));
        var deleteOn = await app.Database.Get<DateTime>("select inactivity_delete_on_utc from users where id = $1", id);
        Assert.InRange(deleteOn, DateTime.UtcNow.AddMonths(4).AddDays(-4), DateTime.UtcNow.AddMonths(4).AddDays(3));
        var message = server.Messages.Single(x => IsAbout(x, email));
        var date = deleteOn.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);
        Assert.Contains(date, message.Subject);
        Assert.Contains($"all data in it will be deleted on {date}", message.TextBody);
        Assert.Contains($"{ADDRESS}/login", message.TextBody);
        Assert.Contains("Will be deleted:", await app.Client.GetPage("/settings/accounts"));

        // The next one after two weeks, with the same date
        await SetEmailed(id, 13, -60);
        await RunTask();
        Assert.Equal(1, Count(server, email));
        await SetEmailed(id, 14, -60);
        await RunTask();
        Assert.Equal(2, Count(server, email));

        // The day in the email is there, but it isn't 7 months: like after the settings changed
        await SetEmailed(id, 3, 1);
        await RunTask();
        Assert.True(await Is(id, "true"));
        await SetUnused(id, "7 months 2 days");
        await RunTask();
        Assert.False(await Is(id, "true"));
        Assert.Equal(0L, await app.Database.Get<long>("select count(*) from notes where user_id = $1", id));
        Assert.Equal(2, Count(server, email));
        Assert.True(await app.Database.Get<bool>("select user_id is null from access_log_entries where about_user_id = $1 and action = 'Deleted the inactive account'", id));
        Assert.Contains("by the app", await app.Client.GetPage("/settings/log"));
        Assert.True(await Is(active.Id, "inactivity_emailed_on_utc is null"));
    }

    [Fact]
    public async Task Any_use_stops_it()
    {
        using var server = new MailServer();
        await SetUpEmail(server);
        const string STOPPED = "last_activity_date_utc > now() - interval '1 minute' and inactivity_emailed_on_utc is null and inactivity_delete_on_utc is null";
        var (client, email, id) = await Add();
        _ = await client.Post("/settings/api-keys", new() { ["Name"] = "key", ["HasFullAccess"] = "true" });
        var key = Regex.Match(await client.GetPage("/settings/api-keys"), "value=\"(fn_[A-Za-z0-9]{43})\"").Groups[1].Value;
        Assert.True(await Is(id, STOPPED));

        async Task MakeInactive()
        {
            await SetUnused(id, "8 months");
            await SetEmailed(id, 5, 1);
            await app.Database.Execute("update api_keys set last_used_on_utc = null where user_id = $1", id);
        }
        await MakeInactive();
        _ = await client.GetPage("/notes");
        Assert.True(await Is(id, STOPPED));
        await MakeInactive();
        using (var response = await Client.Api(app.Address, HttpMethod.Get, "/api/Note/GetNotes", key))
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(await Is(id, STOPPED));
        await RunTask();
        Assert.True(await Is(id, "true"));

        // Off, they can't sign in to stop it. The months start again when it is on.
        _ = await app.Client.Post("/settings/accounts/active", new() { ["id"] = id, ["isActive"] = "false" });
        await MakeInactive();
        await RunTask();
        Assert.True(await Is(id, "inactivity_emailed_on_utc < now() - interval '4 days'"));
        _ = await app.Client.Post("/settings/accounts/active", new() { ["id"] = id, ["isActive"] = "true" });
        Assert.True(await Is(id, STOPPED));

        // Not an administrator
        await MakeInactive();
        await app.Database.Execute("update users set role_ids = '{administrator}' where id = $1", id);
        await RunTask();
        Assert.True(await Is(id, "true"));
        await app.Database.Execute("update users set role_ids = '{}' where id = $1", id);
        Assert.Equal(0, Count(server, email));
        await RunTask();
        Assert.False(await Is(id, "true"));
    }

    [Fact]
    public async Task Nobody_is_deleted_without_emails()
    {
        using var server = new MailServer();
        await SetUpEmail(server);
        var (_, email, id) = await Add();
        const string IN_30_DAYS = "inactivity_delete_on_utc between now() + interval '30 days' and now() + interval '31 days'";

        // Refused: it waits, and the account isn't warned
        await SetUnused(id, "9 months");
        server.RefusesAddress = true;
        await RunTask();
        Assert.True(await Is(id, "inactivity_emailed_on_utc is null"));
        Assert.Contains("Not emailed about it yet", await app.Client.GetPage("/settings/accounts"));
        // Also not when the day is there
        await app.Database.Execute("update users set inactivity_delete_on_utc = now() - interval '1 day' where id = $1", id);
        await RunTask();
        Assert.True(await Is(id, "true"));
        await app.Database.Execute("update queued_emails set expires_on_utc = now() where user_id = $1", id);
        server.RefusesAddress = false;
        _ = await app.Client.Post("/settings/emails/retry", []);
        await WaitFor(() => app.Database.Get<bool>("select exists (select 1 from queued_emails where user_id = $1 and failed_on_utc is not null)", id));
        await RunTask();
        Assert.Equal(1, Count(server, email));
        Assert.True(await Is(id, IN_30_DAYS));

        // The emails stopped for a while
        await SetEmailed(id, 25, 1);
        await RunTask();
        Assert.Equal(2, Count(server, email));
        Assert.True(await Is(id, IN_30_DAYS));

        // The app was off, so nobody could sign in
        await SetEmailed(id, 5, 1);
        await RunTask(wasOff: true);
        Assert.True(await Is(id, "inactivity_delete_on_utc > now() + interval '13 days'"));

        // Email isn't set up anymore, or it is turned off
        await SetEmailed(id, 5, 1);
        _ = await app.Client.Post("/settings/email", new() { ["Host"] = "" });
        await RunTask();
        Assert.True(await Is(id, "true"));
        Assert.Contains("no-inactivity-emails", await app.Client.GetPage("/settings/accounts"));
        await SetUpEmail(server);
        Assert.Equal(HttpStatusCode.Redirect, await Save("false", "3", "7"));
        await RunTask();
        Assert.True(await Is(id, "true"));
        Assert.DoesNotContain("data-inactive", await app.Client.GetPage("/settings/accounts"));
    }

    [Fact]
    public async Task Settings()
    {
        foreach (var (inactive, delete) in new[] { ("0", "7"), ("3", "3"), ("7", "3"), ("3", "121"), ("x", "7"), ("3", "") })
        {
            using var response = await app.Client.Post("/settings/accounts/inactivity", new() { ["IsEnabled"] = "true", ["InactiveMonths"] = inactive, ["DeleteMonths"] = delete });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("Not saved.", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        }
        Assert.Equal(HttpStatusCode.Redirect, await Save("false", "2", "5"));
        var page = await app.Client.GetPage("/settings/accounts");
        Assert.Matches("name=\"InactiveMonths\"[^>]*value=\"2\"", page);
        Assert.Matches("name=\"DeleteMonths\"[^>]*value=\"5\"", page);
        Assert.DoesNotMatch("id=\"inactivity-enabled\"[^>]*checked", page);
        Assert.Equal("Never", await app.Database.Get<string>("select details from access_log_entries where action like 'Changed when inactive%' order by created_on_utc desc limit 1"));
        Assert.Equal(HttpStatusCode.Redirect, await Save("true", "3", "7"));
        Assert.Matches("id=\"inactivity-enabled\"[^>]*checked", await app.Client.GetPage("/settings/accounts"));
    }
}
