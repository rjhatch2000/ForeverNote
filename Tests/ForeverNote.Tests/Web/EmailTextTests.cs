using ForeverNote.Core.Domain.Messages;
using ForeverNote.Services.Alerts;
using ForeverNote.Tests.Infrastructure;
using MimeKit;
using System.Net;
using System.Text.Json;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// The texts of the emails, that an administrator can change. Has its own app, because they are for everyone.
/// </summary>
public class EmailTextTests(OwnAppWithTasks app) : IClassFixture<OwnAppWithTasks>
{
    private async Task<(HttpStatusCode Status, string Text)> Save(string kind, string subject, string body, bool isHtml, string action = "")
    {
        using var response = await app.Client.Post($"/settings/email-texts/{kind}{action}", new() { ["subject"] = subject, ["body"] = body, ["isHtml"] = isHtml ? "true" : "false" });
        return (response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    private Task<string?> Get(string column, QueuedEmailKind kind) => app.Database.Get<string>($"select {column} from message_templates where kind = $1", (int)kind);

    private async Task SetUpEmail(MailServer server)
    {
        _ = await app.Client.Post("/settings/email", server.GetSettings());
        _ = await app.Client.Post("/settings/accounts/registration", new() { ["Mode"] = "Closed", ["Address"] = "https://notes.example.com" });
    }

    private static async Task<MimeMessage> WaitForMessage(MailServer server, string to)
    {
        await WaitFor(() => Task.FromResult(server.Messages.Any(x => x.To.Mailboxes.Single().Address == to)), seconds: 30);
        return server.Messages.Single(x => x.To.Mailboxes.Single().Address == to);
    }

    [Fact]
    public async Task Every_email_has_a_good_text()
    {
        var page = await app.Client.GetPage("/settings/email-texts");
        foreach (var kind in Enum.GetValues<QueuedEmailKind>().Where(x => x != QueuedEmailKind.Other))
        {
            Assert.Null(EmailTemplates.GetError(kind, EmailTemplates.Clean(new((await Get("subject", kind))!, (await Get("body", kind))!, false))));
            Assert.Contains($"/settings/email-texts/{kind}\"", page);
            Assert.Contains("{AppName}", await app.Client.GetPage($"/settings/email-texts/{kind}"));
        }
        foreach (var kind in new[] { "Other", "Nothing", "99" })
        {
            using var response = await app.Client.Get($"/settings/email-texts/{kind}");
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest, $"{kind} gave {response.StatusCode}");
        }
    }

    [Fact]
    public async Task Html_is_sent_with_a_plain_text()
    {
        using var server = new MailServer();
        await SetUpEmail(server);
        Assert.Contains("needs {Link}", (await Save("Invitation", "Hi", "<p>nothing</p>", true)).Text);
        Assert.Equal(HttpStatusCode.Redirect, (await Save("Invitation", "Join {AppName}", "<h1>Hi {Email}</h1><script>x()</script><p><a href=\"http://{Link}\">Join</a></p>", true)).Status);
        Assert.Equal("<h1>Hi {Email}</h1><p><a href=\"{Link}\">Join</a></p>", await Get("body", QueuedEmailKind.Invitation));
        Assert.Equal(App.EMAIL, await app.Database.Get<string>("select user_email from access_log_entries where action = 'Changed the text of the email' and about = 'Invitation' limit 1"));

        var email = $"{NewName("t").Replace(" ", "")}@example.com";
        _ = await app.Client.Post("/settings/invitations", new() { ["email"] = email });
        var message = await WaitForMessage(server, email);
        Assert.Equal("Join Forever Note", message.Subject);
        Assert.Matches("<h1>Hi " + email + "</h1><p><a href=\"https://notes\\.example\\.com/invitation/\\w{43}\">Join</a></p>", message.HtmlBody);
        Assert.Matches($"^Hi {email}\\s+Join \\(https://notes\\.example\\.com/invitation/\\w{{43}}\\)\\s*$", message.TextBody);
        Assert.Equal("multipart/alternative", message.Body!.ContentType.MimeType);

        // Back to what the app came with
        Assert.Contains("Back to the Original", await app.Client.GetPage("/settings/email-texts/Invitation"));
        _ = await app.Client.Post("/settings/email-texts/Invitation/reset", []);
        Assert.True(await app.Database.Get<bool>("select not is_html and body = default_body and subject = default_subject from message_templates where kind = 3"));
        Assert.DoesNotContain("Back to the Original", await app.Client.GetPage("/settings/email-texts/Invitation"));
    }

    [Fact]
    public async Task What_someone_wrote_cant_add_html()
    {
        using var server = new MailServer();
        await SetUpEmail(server);
        _ = await Save("Alert", "Alert: {NoteTitle}", "<p>{NoteTitle}</p><p>{Message}</p>", true);
        var id = await app.AddNote("<img src=x> {Message}");
        _ = await app.AddAlert(id, DateTime.UtcNow.AddSeconds(1), "<b>bold</b> {Time}", delivery: 3);
        var message = await WaitForMessage(server, "me@example.com");
        Assert.Equal("Alert: <img src=x> {Message}", message.Subject);
        Assert.Contains("<p>&lt;img src=x&gt; {Message}</p><p>&lt;b&gt;bold&lt;/b&gt; {Time}</p>", message.HtmlBody);
        Assert.StartsWith("<img src=x> {Message}", message.TextBody);
        _ = await app.Client.Post("/settings/email-texts/Alert/reset", []);
    }

    [Fact]
    public async Task Preview_and_test()
    {
        using var server = new MailServer();
        await SetUpEmail(server);
        using (var json = JsonDocument.Parse((await Save("PasswordReset", "{AppName}", "<p>{Link}</p><script>x</script>", true, "/preview")).Text))
        {
            Assert.Equal("Forever Note", json.RootElement.GetProperty("subject").GetString());
            Assert.Equal("<p>https://notes.example.com/reset-password/example</p>", json.RootElement.GetProperty("body").GetString());
            Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("error").ValueKind);
        }
        Assert.Contains("{Link}", await Get("body", QueuedEmailKind.PasswordReset));
        Assert.DoesNotContain("<p>", await Get("body", QueuedEmailKind.PasswordReset));

        _ = await Save("Test", "Mine", "It works", false);
        _ = await app.Client.Post("/settings/email/test", []);
        var message = await WaitForMessage(server, "me@example.com");
        Assert.Equal(("Mine", "It works"), (message.Subject, message.TextBody!.Trim()));
        Assert.Null(message.HtmlBody);
    }

    [Fact]
    public async Task Not_for_who_only_changes_the_settings()
    {
        var name = NewName("settings");
        _ = await app.Client.Post("/settings/roles/save", new() { ["id"] = "", ["name"] = name }, extra: [("permissions", "ManageSettings")]);
        var email = $"{NewName("m").Replace(" ", "")}@example.com";
        using var other = await app.AddUser(email);
        await app.Database.Execute("update users set role_ids = array[(select id from roles where name = $1)] where email = $2", name, email);
        var page = await other.GetPage("/settings");
        Assert.Contains("/settings/emails", page);
        Assert.DoesNotContain("/settings/email-texts", page);
        using var get = await other.Get("/settings/email-texts/Alert");
        using var post = await other.Post("/settings/email-texts/Alert", new() { ["subject"] = "s", ["body"] = "{Message}" });
        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden), (get.StatusCode, post.StatusCode));
    }
}
