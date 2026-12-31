using ForeverNote.Tests.Infrastructure;
using System.Net;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// The emails wait in the database until they are sent. Has its own app with the scheduler, because the settings are for everyone.
/// </summary>
public class EmailQueueTests(OwnAppWithTasks app) : IClassFixture<OwnAppWithTasks>
{
    private const string TASK = "from schedule_tasks where type like '%SendEmails%'";

    private static string NewEmail() => $"{NewName("q").Replace(" ", "")}@example.com";

    private async Task SetUpEmail(MailServer server)
    {
        _ = await app.Client.Post("/settings/email", server.GetSettings());
        _ = await app.Client.Post("/settings/accounts/registration", new() { ["Mode"] = "Closed", ["Address"] = "https://notes.example.com" });
    }

    /// <returns>The code in the link</returns>
    private async Task<string> Invite(string email)
    {
        using var response = await app.Client.Post("/settings/invitations", new() { ["email"] = email });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return Regex.Match(await app.Client.GetPage("/settings/invitations"), "id=\"invitation-link\"[^>]*value=\"[^\"]*/invitation/([^\"]*)\"").Groups[1].Value;
    }

    private Task<bool> Is(string email, string condition) => app.Database.Get<bool>($"select exists (select 1 from queued_emails where \"to\" = $1 and {condition})", email);

    private static int Count(MailServer server, string email) => server.Messages.Count(x => x.To.Mailboxes.Single().Address == email);

    // Like the button on the page of the administrator
    private async Task RunTask()
    {
        await WaitFor(() => app.Database.Get<bool>($"select exists (select 1 {TASK} and last_success_utc is not null)"), seconds: 30);
        var before = await app.Database.Get<DateTime>($"select last_success_utc {TASK}");
        _ = await app.Client.Post("/scheduletasks/run", new() { ["taskId"] = (await app.Database.Get<string>($"select id {TASK}"))! });
        await WaitFor(async () => await app.Database.Get<DateTime>($"select last_success_utc {TASK}") > before, seconds: 20);
    }

    [Fact]
    public async Task It_waits_until_the_server_works_again()
    {
        using var server = new MailServer { RefusesAddress = true };
        await SetUpEmail(server);
        var email = NewEmail();
        var code = await Invite(email);
        await WaitFor(() => Is(email, "last_error like '%no such person%' and sent_tries = 1 and dont_send_before_date_utc > now() + interval '30 seconds'"));
        // The link can't be read in the database, or on the page
        Assert.True(await Is(email, "body is not null"));
        Assert.Equal(0L, await app.Database.Get<long>("select count(*) from queued_emails x where x::text like '%' || $1 || '%' or body like '%invitation%'", code));
        var page = await app.Client.GetPage("/settings/emails");
        Assert.Contains("no such person", page);
        Assert.Contains($"Cancel the email to {email}", page);
        Assert.DoesNotContain(code, page);
        Assert.Contains("1 waiting", await app.Client.GetPage("/settings"));

        // The task doesn't try it before it is time
        await RunTask();
        Assert.True(await Is(email, "sent_tries = 1"));
        await app.Database.Execute("update queued_emails set dont_send_before_date_utc = now() where \"to\" = $1", email);
        await RunTask();
        Assert.True(await Is(email, "sent_tries = 2 and dont_send_before_date_utc > now() + interval '4 minutes'"));

        server.RefusesAddress = false;
        await app.Database.Execute("update queued_emails set dont_send_before_date_utc = now() where \"to\" = $1", email);
        await RunTask();
        await RunTask();
        Assert.Equal(1, Count(server, email));
        Assert.Contains($"/invitation/{code}", server.Messages.Single(x => x.To.Mailboxes.Single().Address == email).TextBody);
        Assert.True(await Is(email, "sent_on_utc is not null and body is null and subject is null and last_error is null"));
        Assert.DoesNotContain($"Cancel the email to {email}", await app.Client.GetPage("/settings/emails"));
    }

    [Fact]
    public async Task What_is_too_old_or_not_needed_isnt_sent()
    {
        using var server = new MailServer { RefusesAddress = true };
        await SetUpEmail(server);
        var (old, cancelled, off, deleted, moved, sent) = (NewEmail(), NewEmail(), NewEmail(), NewEmail(), NewEmail(), NewEmail());
        foreach (var email in new[] { off, deleted })
        {
            _ = await app.AddUser(email);
            var id = (await app.Database.Get<string>("select id from users where email = $1", email))!;
            await app.Database.Execute("delete from queued_emails where \"to\" = $1", email);
            _ = await app.Client.Post("/settings/accounts/resetlink", new() { ["id"] = id });
            // Not longer than the link works
            await WaitFor(() => Is(email, "last_error is not null and expires_on_utc < now() + interval '61 minutes'"));
            _ = await app.Client.Post("/settings/accounts/active", new() { ["id"] = id, ["isActive"] = "false" });
            if (email == deleted)
                _ = await app.Client.Post("/settings/accounts/delete", new() { ["id"] = id });
        }
        Assert.False(await Is(deleted, "true"));

        foreach (var email in new[] { old, cancelled, moved, sent })
        {
            _ = await Invite(email);
            await WaitFor(() => Is(email, "last_error is not null"));
        }
        await app.Database.Execute("update queued_emails set expires_on_utc = now() where \"to\" = $1", old);
        await app.Database.Execute("update queued_emails set body = 'other keys' where \"to\" = $1", moved);
        _ = await app.Client.Post("/settings/emails/cancel", new() { ["id"] = (await app.Database.Get<string>("select id from queued_emails where \"to\" = $1", cancelled))! });
        Assert.Contains("Cancelled an email to", await app.Client.GetPage("/settings/log"));

        server.RefusesAddress = false;
        _ = await app.Client.Post("/settings/emails/retry", []);
        await WaitFor(() => Is(sent, "sent_on_utc is not null"), seconds: 20);
        await RunTask();
        Assert.Equal(sent, Assert.Single(server.Messages).To.Mailboxes.Single().Address);
        Assert.True(await Is(old, "failed_on_utc is not null and body is null"));
        Assert.True(await Is(moved, "failed_on_utc is not null and last_error like '%was moved%'"));
        Assert.False(await Is(cancelled, "true"));
        Assert.False(await Is(off, "true"));

        // Not kept forever
        await app.Database.Execute("update queued_emails set created_on_utc = now() - interval '31 days' where \"to\" = $1", sent);
        await RunTask();
        Assert.False(await Is(sent, "true"));
        Assert.True(await Is(old, "true"));
    }

    [Fact]
    public async Task They_wait_while_the_task_is_off()
    {
        using var server = new MailServer();
        await SetUpEmail(server);
        await WaitFor(() => app.Database.Get<bool>($"select exists (select 1 {TASK})"), seconds: 30);
        await app.Database.Execute($"update schedule_tasks set enabled = false where id = (select id {TASK})");
        var email = NewEmail();
        _ = await Invite(email);
        await Task.Delay(500, TestContext.Current.CancellationToken);
        Assert.True(await Is(email, "sent_tries = 0 and sent_on_utc is null"));
        await app.Database.Execute($"update schedule_tasks set enabled = true where id = (select id {TASK})");
        await RunTask();
        Assert.Equal(1, Count(server, email));
    }
}
