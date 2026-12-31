using ForeverNote.Tests.Infrastructure;
using System.Net;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// Making an account yourself, and inviting others. Has its own app, because the settings are for everyone.
/// The tests of one class run one after another. Each starts without email, and with registering closed.
/// </summary>
public class RegistrationTests(OwnApp app) : IClassFixture<OwnApp>, IAsyncLifetime
{
    private const string PASSWORD = "password-of-another";
    private const string ADDRESS = "https://notes.example.com/app";

    private static string NewEmail() => $"{NewName("r").Replace(" ", "")}@example.com";

    public async ValueTask InitializeAsync()
    {
        _ = await app.Client.Post("/settings/email", []);
        await Save("Closed");
        await SaveUserRole();
    }

    // What everyone can do
    private async Task SaveUserRole(params string[] permissions)
    {
        using var response = await app.Client.Post("/settings/roles/save", new() { ["id"] = "user" }, extra: permissions.Select(x => ("permissions", x)));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    public ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    private async Task Save(string mode)
    {
        using var response = await app.Client.Post("/settings/accounts/registration", new() { ["Mode"] = mode, ["Address"] = ADDRESS + "/" });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private static Dictionary<string, string> Form(string email, string password = PASSWORD, string? repeated = null) =>
        new() { ["Email"] = email, ["Password"] = password, ["ConfirmPassword"] = repeated ?? password };

    private static async Task<(HttpStatusCode Status, string Text)> Post(Client client, string url, Dictionary<string, string> fields, string tokenPage = "/register")
    {
        using var response = await client.Post(url, fields, tokenPage: tokenPage);
        var text = response.StatusCode == HttpStatusCode.Redirect && response.Headers.Location!.ToString() == "/register/done"
            ? await client.GetPage("/register/done") : await response.Content.ReadAsStringAsync();
        return (response.StatusCode, WebUtility.HtmlDecode(text));
    }

    private Task<string?> GetId(string email) => app.Database.Get<string>("select id from users where email = $1", email);

    private static async Task<string> GetLink(Client client, string email)
    {
        using var response = await client.Post("/settings/invitations", new() { ["email"] = email });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var link = Regex.Match(await client.GetPage("/settings/invitations"), "id=\"invitation-link\"[^>]*value=\"([^\"]*)\"").Groups[1].Value;
        Assert.StartsWith(ADDRESS + "/invitation/", link);
        return link[ADDRESS.Length..];
    }

    private async Task<HttpStatusCode> GetStatus(string url)
    {
        using var visitor = app.CreateClient();
        using var response = await visitor.Get(url);
        return response.StatusCode;
    }

    private static string GetEmailedLink(MimeKit.MimeMessage message) => Regex.Match(message.TextBody!, Regex.Escape(ADDRESS) + @"(/invitation/\w+)").Groups[1].Value;

    [Fact]
    public async Task Closed()
    {
        var email = NewEmail();
        using var visitor = app.CreateClient();
        Assert.DoesNotContain("href=\"/register\"", await visitor.GetPage("/login"), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.Redirect, await GetStatus("/register"));
        Assert.Equal(HttpStatusCode.Redirect, (await Post(visitor, "/register", Form(email), "/login")).Status);
        Assert.Null(await GetId(email));
    }

    [Fact]
    public async Task Open_without_email()
    {
        await Save("Open");
        var email = NewEmail();
        using var visitor = app.CreateClient();
        Assert.Contains("href=\"/register\"", await visitor.GetPage("/login"), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Use at least 8", (await Post(visitor, "/register", Form(email, "short"))).Text);
        Assert.Contains("not the same", (await Post(visitor, "/register", Form(email, repeated: "other"))).Text);
        Assert.Contains("Enter an email", (await Post(visitor, "/register", Form("nobody"))).Text);
        Assert.Contains("Enter an email", (await Post(visitor, "/register", Form($"Bill <{email}>"))).Text);
        Assert.Contains("already an account", (await Post(visitor, "/register", Form(App.EMAIL.ToUpperInvariant()))).Text);
        Assert.Null(await GetId(email));

        // Fields that aren't on the form change nothing
        Assert.Equal(HttpStatusCode.Redirect, (await Post(visitor, "/register", new(Form($" {email.ToUpperInvariant()} ")) { ["RoleIds"] = "administrator", ["RoleIds[0]"] = "administrator" })).Status);
        // Signed in already
        _ = await visitor.GetPage("/notes");
        Assert.Equal("{}|true", await app.Database.Get<string>("select concat_ws('|', role_ids::text, active::text) from users where email = $1", email));
        Assert.True(await app.CreateClient().SignIn(email, PASSWORD));
    }

    [Fact]
    public async Task Approval()
    {
        await Save("Approval");
        var (yes, no) = (NewEmail(), NewEmail());
        foreach (var email in new[] { yes, no })
        {
            using var visitor = app.CreateClient();
            Assert.Contains("waiting for the administrator", (await Post(visitor, "/register", Form(email))).Text);
            using var notes = await visitor.Get("/notes");
            Assert.Equal(HttpStatusCode.Redirect, notes.StatusCode);
        }

        async Task<string> GetSignInText(string password)
        {
            using var visitor = app.CreateClient();
            return (await Post(visitor, "/Login/Login", new() { ["Email"] = yes, ["Password"] = password }, "/login")).Text;
        }
        Assert.Contains("hasn't approved", await GetSignInText(PASSWORD));
        // Only who knows the password hears that there is an account
        Assert.DoesNotContain("hasn't approved", await GetSignInText("wrong-password"));

        Assert.Contains("2 people", await app.Client.GetPage("/"));
        var page = await app.Client.GetPage("/settings/accounts");
        Assert.Contains($"Approve {yes}", page);
        Assert.DoesNotContain($"data-email=\"{yes}\"", page);
        var (yesId, noId) = ((await GetId(yes))!, (await GetId(no))!);
        using (var other = await app.AddUser(NewEmail()))
        {
            foreach (var action in new[] { "approve", "decline", "registration", "roles" })
                Assert.Equal(HttpStatusCode.Forbidden, (await Post(other, $"/settings/accounts/{action}", new() { ["id"] = yesId, ["Mode"] = "Open", ["roleIds"] = "inviter" }, "/tags")).Status);
            Assert.DoesNotContain("waiting-accounts", await other.GetPage("/"));
        }
        // Only with Approve
        Assert.Equal(HttpStatusCode.NotFound, (await Post(app.Client, "/settings/accounts/active", new() { ["id"] = yesId, ["isActive"] = "true" })).Status);

        _ = await app.Client.Post("/settings/accounts/approve", new() { ["id"] = yesId });
        _ = await app.Client.Post("/settings/accounts/decline", new() { ["id"] = noId });
        Assert.True(await app.CreateClient().SignIn(yes, PASSWORD));
        Assert.Null(await GetId(no));
        // It is an account like the others now, that can't be deleted with it
        Assert.Equal(HttpStatusCode.NotFound, (await Post(app.Client, "/settings/accounts/decline", new() { ["id"] = yesId })).Status);
        Assert.NotNull(await GetId(yes));
        Assert.DoesNotContain("waiting-accounts", await app.Client.GetPage("/"));
    }

    [Fact]
    public async Task With_email_the_address_is_checked()
    {
        using var server = new MailServer();
        _ = await app.Client.Post("/settings/email", server.GetSettings());
        await Save("Approval");
        var email = NewEmail();
        using var visitor = app.CreateClient();
        Assert.DoesNotContain("type=\"password\"", await visitor.GetPage("/register"));

        // No difference on the page between an address with and without an account
        var answer = (await Post(visitor, "/register", Form(email))).Text;
        Assert.Contains("Look in your mailbox", answer);
        Assert.Equal(answer, (await Post(visitor, "/register", Form(App.EMAIL))).Text);
        // Not another email right away
        Assert.Equal(answer, (await Post(visitor, "/register", Form(email))).Text);
        Assert.Equal(answer, (await Post(visitor, "/register", Form(App.EMAIL))).Text);
        await server.WaitForMessages(2);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Equal(2, server.Messages.Count);
        Assert.Null(await GetId(email));
        Assert.DoesNotContain("/invitation/", server.Messages.Single(x => x.To.Mailboxes.Single().Address == App.EMAIL).TextBody);

        var link = GetEmailedLink(server.Messages.Single(x => x.To.Mailboxes.Single().Address == email));
        Assert.Contains(email, await visitor.GetPage(link));
        // Another address isn't checked, so it isn't used
        Assert.Contains("waiting for the administrator", (await Post(visitor, link, Form("else@example.com"))).Text);
        Assert.Null(await GetId("else@example.com"));
        Assert.Equal(HttpStatusCode.NotFound, await GetStatus(link));

        // The administrator hears about it, and then the user
        await server.WaitForMessages(3);
        Assert.Contains(server.Messages, x => x.Subject == $"{email} wants to use Forever Note" && x.To.Mailboxes.Single().Address == "me@example.com");
        _ = await app.Client.Post("/settings/accounts/approve", new() { ["id"] = (await GetId(email))! });
        await server.WaitForMessages(4);
        Assert.Contains($"{ADDRESS}/login", server.Messages.Single(x => x.Subject!.StartsWith("You can use")).TextBody);
        Assert.True(await app.CreateClient().SignIn(email, PASSWORD));

        // With a problem with the server the email waits
        server.RefusesAddress = true;
        var late = NewEmail();
        Assert.Contains("Look in your mailbox", (await Post(visitor, "/register", Form(late))).Text);
        await WaitFor(() => app.Database.Get<bool>("select exists (select 1 from queued_emails where \"to\" = $1 and last_error is not null)", late));
        server.RefusesAddress = false;
        _ = await app.Client.Post("/settings/emails/retry", []);
        await server.WaitForMessages(5);
        // Closed in the meantime
        var lateLink = GetEmailedLink(server.Messages.Single(x => x.To.Mailboxes.Single().Address == late));
        await Save("Closed");
        Assert.Equal(HttpStatusCode.NotFound, await GetStatus(lateLink));
        Assert.Equal(HttpStatusCode.NotFound, (await Post(visitor, lateLink, Form(late), "/login")).Status);
        Assert.Null(await GetId(late));
    }

    [Fact]
    public async Task Invitation()
    {
        var email = NewEmail();
        var first = await GetLink(app.Client, email);
        var link = await GetLink(app.Client, email);
        // Only the last one, and it isn't in the database or shown again
        Assert.Equal(HttpStatusCode.NotFound, await GetStatus(first));
        Assert.DoesNotContain(link, await app.Client.GetPage("/settings/invitations"));
        Assert.Equal(0L, await app.Database.Get<long>("select count(*) from invitations x where x::text like '%' || $1 || '%'", link.Split('/').Last()));
        Assert.Equal(HttpStatusCode.NotFound, await GetStatus("/invitation/abc"));

        using var visitor = app.CreateClient();
        Assert.Contains("Use at least 8", (await Post(visitor, link, Form("", "short"), link)).Text);
        // Two at the same time
        using var second = app.CreateClient();
        _ = await visitor.GetPage(link);
        _ = await second.GetPage(link);
        var results = await Task.WhenAll(Post(visitor, link, Form(""), link), Post(second, link, Form(""), link));
        _ = Assert.Single(results, x => x.Status == HttpStatusCode.Redirect);
        Assert.Equal(1L, await app.Database.Get<long>("select count(*) from users where email = $1 and active and role_ids = '{}'", email));
        Assert.Contains("Made an account", await app.Client.GetPage("/settings/invitations"));
        Assert.Contains("already an account", (await Post(app.Client, "/settings/invitations", new() { ["email"] = email })).Text);

        // Canceled, and too old
        var canceled = await GetLink(app.Client, NewEmail());
        _ = await app.Client.Post("/settings/invitations/cancel", new() { ["id"] = (await app.Database.Get<string>("select id from invitations order by created_on_utc desc limit 1"))! });
        Assert.Equal(HttpStatusCode.NotFound, await GetStatus(canceled));
        var old = await GetLink(app.Client, NewEmail());
        await app.Database.Execute("update invitations set expires_on_utc = now() where used_on_utc is null");
        Assert.Equal(HttpStatusCode.NotFound, await GetStatus(old));
    }

    [Fact]
    public async Task Who_can_invite()
    {
        var email = NewEmail();
        using var other = await app.AddUser(email);
        var id = (await GetId(email))!;
        async Task CheckDenied()
        {
            using var page = await other.Get("/settings/invitations");
            Assert.Equal(HttpStatusCode.Forbidden, page.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Post(other, "/settings/invitations", new() { ["email"] = NewEmail() }, "/tags")).Status);
            Assert.DoesNotContain("/settings/invitations", await other.GetPage("/settings"));
        }
        await CheckDenied();

        // One account. The administrator sees what they sent, and not the other way around.
        _ = await app.Client.Post("/settings/accounts/roles", new() { ["id"] = id, ["roleIds"] = "inviter" });
        Assert.Contains("/settings/invitations", await other.GetPage("/settings"));
        var (ofAdmin, ofOther) = (NewEmail(), NewEmail());
        var adminLink = await GetLink(app.Client, ofAdmin);
        var link = await GetLink(other, ofOther);
        Assert.DoesNotContain(ofAdmin, await other.GetPage("/settings/invitations"));
        Assert.Contains($"Invited by {email}", await app.Client.GetPage("/settings/invitations"));
        _ = await other.Post("/settings/invitations/cancel", new() { ["id"] = (await app.Database.Get<string>("select id from invitations where email = $1", ofAdmin))! });
        Assert.Equal(HttpStatusCode.OK, await GetStatus(adminLink));

        // Not needed: the approval of the administrator
        await Save("Approval");
        using (var visitor = app.CreateClient())
        {
            Assert.Equal(HttpStatusCode.Redirect, (await Post(visitor, link, Form(""), link)).Status);
            _ = await visitor.GetPage("/notes");
        }

        // Not anymore: the links stop too
        var late = await GetLink(other, NewEmail());
        _ = await app.Client.Post("/settings/accounts/roles", new() { ["id"] = id });
        Assert.Equal(HttpStatusCode.NotFound, await GetStatus(late));
        await CheckDenied();

        // Everyone, with a limit
        await Save("Closed");
        await SaveUserRole("InviteOthers");
        Assert.Equal(HttpStatusCode.OK, await GetStatus(late));
        for (var i = 2; i < 10; i++)
            _ = await GetLink(other, NewEmail());
        Assert.Contains("10 people a day", (await Post(other, "/settings/invitations", new() { ["email"] = NewEmail() }, "/tags")).Text);
        // Of someone who was switched off
        _ = await app.Client.Post("/settings/accounts/active", new() { ["id"] = id, ["isActive"] = "false" });
        Assert.Equal(HttpStatusCode.NotFound, await GetStatus(late));
    }

    [Fact]
    public async Task Invitation_by_email()
    {
        using var server = new MailServer();
        _ = await app.Client.Post("/settings/email", server.GetSettings());
        var email = NewEmail();
        var link = await GetLink(app.Client, email);
        await server.WaitForMessages(1);
        var message = Assert.Single(server.Messages);
        Assert.Equal(email, message.To.Mailboxes.Single().Address);
        Assert.Equal(link, GetEmailedLink(message));

        // The link is there for when the email isn't
        server.RefusesAddress = true;
        Assert.Equal(HttpStatusCode.OK, await GetStatus(await GetLink(app.Client, NewEmail())));
    }

    [Fact]
    public async Task Forgotten_password()
    {
        var email = NewEmail();
        using var signedIn = await app.AddUser(email);
        var id = (await GetId(email))!;
        using var visitor = app.CreateClient();
        // Not without email
        Assert.DoesNotContain("reset-email", await visitor.GetPage("/Login/ForgotPassword"));
        using var server = new MailServer();
        _ = await app.Client.Post("/settings/email", server.GetSettings());
        Assert.Contains("reset-email", await visitor.GetPage("/Login/ForgotPassword"));

        async Task<string> Ask(string address) => (await Post(visitor, "/Login/SendResetLink", new() { ["email"] = address }, "/Login/ForgotPassword")).Text;
        async Task<string> GetResetLink()
        {
            var count = server.Messages.Count;
            _ = await Ask(email);
            await WaitFor(() => Task.FromResult(server.Messages.Count > count));
            var message = server.Messages.Last();
            Assert.Equal(email, message.To.Mailboxes.Single().Address);
            return Regex.Match(message.TextBody!, Regex.Escape(ADDRESS) + @"(/reset-password/\w+)").Groups[1].Value;
        }
        Task Forget() => app.Database.Execute("update password_resets set created_on_utc = created_on_utc - interval '6 minutes' where user_id = $1", id);
        static Dictionary<string, string> Passwords(string password, string? repeated = null) => new() { ["NewPassword"] = password, ["ConfirmPassword"] = repeated ?? password };

        Assert.Contains("Enter an email", await Ask("nobody"));
        // The same answer with and without an account, and one email
        var answer = await Ask(NewEmail());
        Assert.Contains("If there is an account", answer);
        var first = await GetResetLink();
        Assert.Equal(answer, await Ask(email.ToUpperInvariant()));
        await Task.Delay(500, TestContext.Current.CancellationToken);
        _ = Assert.Single(server.Messages);
        Assert.Equal(0L, await app.Database.Get<long>("select count(*) from password_resets x where x::text like '%' || $1 || '%'", first.Split('/').Last()));

        // It can't be used for another account with the form for the code of the file
        Assert.Contains("isn't right", (await Post(visitor, "/Login/ResetPassword", new(Passwords("a-stolen-password")) { ["Code"] = first.Split('/').Last(), ["Email"] = App.EMAIL })).Text);

        Assert.Contains(email, await visitor.GetPage(first));
        Assert.Contains("Use at least 8", (await Post(visitor, first, Passwords("short"))).Text);
        Assert.Contains("not the same", (await Post(visitor, first, Passwords("a-new-password", "other"))).Text);
        Assert.True(await app.CreateClient().SignIn(email, PASSWORD));

        // Also when wrong passwords blocked the login. Two links work until one is used.
        await Forget();
        var second = await GetResetLink();
        for (var i = 0; i < 5; i++)
            Assert.False(await app.CreateClient().SignIn(email, "wrong"));
        Assert.Equal(HttpStatusCode.Redirect, (await Post(visitor, second, Passwords("a-new-password"))).Status);
        Assert.Contains("Your password was changed", await visitor.GetPage("/login"));
        Assert.False(await app.CreateClient().SignIn(email, PASSWORD));
        Assert.True(await app.CreateClient().SignIn(email, "a-new-password"));
        using (var response = await signedIn.Get("/notes"))
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        foreach (var link in new[] { first, second, "/reset-password/abc" })
        {
            Assert.Equal(HttpStatusCode.NotFound, await GetStatus(link));
            Assert.Equal(HttpStatusCode.NotFound, (await Post(visitor, link, Passwords("a-third-password"))).Status);
        }

        // Too old, and after the user chose another password
        await Forget();
        var old = await GetResetLink();
        await app.Database.Execute("update password_resets set expires_on_utc = now() where user_id = $1", id);
        Assert.Equal(HttpStatusCode.NotFound, await GetStatus(old));
        await Forget();
        var replaced = await GetResetLink();
        await app.Database.Execute("update users set password_change_date_utc = now() + interval '1 second' where id = $1", id);
        Assert.Equal(HttpStatusCode.NotFound, await GetStatus(replaced));
        // Until that password is really in the past
        await Task.Delay(1100, TestContext.Current.CancellationToken);

        // An email that can't be sent waits, and nobody who is switched off gets one
        await Forget();
        server.RefusesAddress = true;
        var count = server.Messages.Count;
        _ = await Ask(email);
        await WaitFor(() => app.Database.Get<bool>("select exists (select 1 from queued_emails where user_id = $1 and last_error is not null)", id));
        server.RefusesAddress = false;
        _ = await app.Client.Post("/settings/emails/retry", []);
        await server.WaitForMessages(count + 1);
        var last = Regex.Match(server.Messages.Last().TextBody!, Regex.Escape(ADDRESS) + @"(/reset-password/\w+)").Groups[1].Value;
        Assert.Equal(HttpStatusCode.OK, await GetStatus(last));
        _ = await app.Client.Post("/settings/accounts/active", new() { ["id"] = id, ["isActive"] = "false" });
        Assert.Equal(HttpStatusCode.NotFound, await GetStatus(last));
        await Forget();
        var sent = server.Messages.Count;
        Assert.Equal(answer, await Ask(email));
        await Task.Delay(500, TestContext.Current.CancellationToken);
        Assert.Equal(sent, server.Messages.Count);
    }

    [Fact]
    public async Task Settings()
    {
        foreach (var address in new[] { "", "notes.example.com", "javascript:alert(1)", "https://a@example.com", "https://example.com?x=1" })
        {
            var (status, text) = await Post(app.Client, "/settings/accounts/registration", new() { ["Mode"] = "Open", ["Address"] = address });
            Assert.Equal(HttpStatusCode.OK, status);
            Assert.Contains("Enter the address of the app", text);
        }
        Assert.Equal(HttpStatusCode.Redirect, await GetStatus("/register"));
        await Save("Approval");
        var page = await app.Client.GetPage("/settings/accounts");
        Assert.Matches("id=\"registration-approval\"[^>]*checked", page);
        Assert.Contains($"value=\"{ADDRESS}\"", page);
    }
}
