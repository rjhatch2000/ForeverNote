using ForeverNote.Tests.Infrastructure;
using Npgsql;
using System.Net;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// What someone can do with a role, and what not. Has its own app, because the roles are for everyone.
/// </summary>
public class RoleTests(OwnApp app) : IClassFixture<OwnApp>
{
    private const string PASSWORD = "password-of-another";

    private sealed record Person(Client Client, string Email, string Id);

    private async Task<Person> Add(params string[] roleIds)
    {
        var email = $"{NewName("p").Replace(" ", "")}@example.com";
        var client = await app.AddUser(email);
        var id = (await app.Database.Get<string>("select id from users where email = $1", email))!;
        if (roleIds.Length > 0)
            Assert.Equal(HttpStatusCode.Redirect, await SetRoles(app.Client, id, roleIds));
        return new(client, email, id);
    }

    private static async Task<HttpStatusCode> Post(Client client, string url, Dictionary<string, string> fields, params (string, string)[] extra)
    {
        using var response = await client.Post(url, fields, extra: extra);
        return response.StatusCode;
    }

    private static Task<HttpStatusCode> SetRoles(Client client, string id, params string[] roleIds) =>
        Post(client, "/settings/accounts/roles", new() { ["id"] = id }, [.. roleIds.Select(x => ("roleIds", x))]);

    private static Task<HttpStatusCode> SaveRole(Client client, string id, string name, params string[] permissions) =>
        Post(client, "/settings/roles/save", new() { ["id"] = id, ["name"] = name }, [.. permissions.Select(x => ("permissions", x))]);

    private async Task<string> AddRole(params string[] permissions)
    {
        var name = NewName("role");
        Assert.Equal(HttpStatusCode.Redirect, await SaveRole(app.Client, "", name, permissions));
        return (await app.Database.Get<string>("select id from roles where name = $1", name))!;
    }

    private Task<string?> GetRoles(string id) => app.Database.Get<string>("select role_ids::text from users where id = $1", id);

    private Task<string?> GetPermissions(string id) => app.Database.Get<string>("select permission_names::text from roles where id = $1", id);

    private static async Task<HttpStatusCode> Get(Client client, string url)
    {
        using var response = await client.Get(url);
        return response.StatusCode;
    }

    [Fact]
    public async Task Support_manages_accounts_and_nothing_else()
    {
        var (support, user) = (await Add("support"), await Add());
        var page = await support.Client.GetPage("/settings/accounts");
        Assert.Contains(user.Email, page);
        Assert.Contains($"Switch off {user.Email}", page);
        // Not those who can do more, or the own one
        Assert.DoesNotContain($"Switch off {App.EMAIL}", page);
        Assert.DoesNotContain($"Switch off {support.Email}", page);
        Assert.DoesNotContain("registration-form", page);
        Assert.DoesNotContain("Save the roles", page);

        Assert.Equal(HttpStatusCode.Redirect, await Post(support.Client, "/settings/accounts/active", new() { ["id"] = user.Id, ["isActive"] = "false" }));
        Assert.Equal(HttpStatusCode.Redirect, await Post(support.Client, "/settings/accounts/active", new() { ["id"] = user.Id, ["isActive"] = "true" }));
        var adminId = (await app.Database.Get<string>("select id from users where email = $1", App.EMAIL))!;
        foreach (var id in new[] { adminId, support.Id })
            foreach (var action in new[] { "active", "resetlink", "unlock" })
                Assert.Equal(HttpStatusCode.NotFound, await Post(support.Client, $"/settings/accounts/{action}", new() { ["id"] = id }));

        foreach (var url in new[] { "/settings/roles", "/settings/log", "/scheduletasks", "/settings/invitations" })
            Assert.Equal(HttpStatusCode.Forbidden, await Get(support.Client, url));
        // The address in the links for a new password is in there
        Assert.Equal(HttpStatusCode.Forbidden, await Post(support.Client, "/settings/accounts/registration", new() { ["Mode"] = "Open", ["Address"] = "https://evil.example.com" }));
        Assert.Equal(HttpStatusCode.Forbidden, await SetRoles(support.Client, support.Id, "administrator"));
        Assert.Equal(HttpStatusCode.Forbidden, await Post(support.Client, "/settings/email", []));

        // Not the notes, like everyone else. Also not for an administrator.
        var title = NewName("secret");
        _ = await user.Client.Post("/Notes/CreateNoteFromModal", new() { ["Title"] = title, ["Body"] = "", ["SelectedNotebookId"] = "", ["Tags"] = "" });
        var noteId = await app.Database.Get<string>("select id from notes where title = $1", title);
        // Signed out by switching it off
        if (noteId == null)
        {
            using var again = app.CreateClient();
            Assert.True(await again.SignIn(user.Email, PASSWORD));
            _ = await again.Post("/Notes/CreateNoteFromModal", new() { ["Title"] = title, ["Body"] = "", ["SelectedNotebookId"] = "", ["Tags"] = "" });
            noteId = await app.Database.Get<string>("select id from notes where title = $1", title);
        }
        Assert.NotNull(noteId);
        foreach (var client in new[] { support.Client, app.Client })
            Assert.Equal(HttpStatusCode.Forbidden, await Get(client, $"/notes/note/{noteId}"));
    }

    [Fact]
    public async Task Seeing_accounts_is_not_changing_them()
    {
        var (viewer, user) = (await Add(await AddRole("ViewAccounts")), await Add());
        var page = await viewer.Client.GetPage("/settings/accounts");
        Assert.Contains(user.Email, page);
        foreach (var text in new[] { "Switch off", "registration-form", "waiting-accounts" })
            Assert.DoesNotContain(text, page);
        foreach (var action in new[] { "/active", "/approve", "/decline", "/unlock", "/resetlink", "/roles", "/registration" })
            Assert.Equal(HttpStatusCode.Forbidden, await Post(viewer.Client, $"/settings/accounts{action}", new() { ["id"] = user.Id }));
    }

    [Fact]
    public async Task Nobody_can_give_more_than_they_have()
    {
        var manageRoles = await AddRole("ManageRoles", "InviteOthers");
        var (manager, user) = (await Add(manageRoles), await Add("support"));

        // Not themselves, not who can do more, not a role that can do more
        Assert.Equal(HttpStatusCode.NotFound, await SetRoles(manager.Client, manager.Id, "administrator"));
        Assert.Equal(HttpStatusCode.NotFound, await SetRoles(manager.Client, user.Id));
        Assert.Equal("{support}", await GetRoles(user.Id));
        var plain = await Add();
        Assert.Equal(HttpStatusCode.Redirect, await SetRoles(manager.Client, plain.Id, "administrator", "support", "inviter", "nothing"));
        Assert.Equal("{inviter}", await GetRoles(plain.Id));

        // Also not by changing a role
        foreach (var (id, name) in new[] { ("", NewName("more")), (manageRoles, "More"), ("support", "Support"), ("administrator", "Administrator"), ("user", "User") })
            Assert.Equal(HttpStatusCode.OK, await SaveRole(manager.Client, id, name, "ManageRoles", "ManageSettings"));
        Assert.Equal("{InviteOthers,ManageRoles}", await GetPermissions(manageRoles));
        Assert.Equal("{ViewAccounts,ManageAccounts,ViewReports,ViewAccountUsage}", await GetPermissions("support"));
        Assert.Equal("{}", await GetPermissions("user"));
        foreach (var id in new[] { "support", "administrator", "user" })
            Assert.Equal(HttpStatusCode.NotFound, await Post(manager.Client, "/settings/roles/delete", new() { ["id"] = id }));
        // Not by who has everything either
        foreach (var id in new[] { "administrator", "user" })
            Assert.Equal(HttpStatusCode.NotFound, await Post(app.Client, "/settings/roles/delete", new() { ["id"] = id }));
        Assert.Equal(HttpStatusCode.OK, await SaveRole(app.Client, "administrator", "Administrator"));
        _ = await app.Client.GetPage("/settings/roles");
    }

    [Fact]
    public async Task Roles_add_up_and_stop_at_once()
    {
        var log = await AddRole("ViewAccessLog");
        var person = await Add(log, "support");
        Assert.Equal(HttpStatusCode.OK, await Get(person.Client, "/settings/log"));
        Assert.Equal(HttpStatusCode.OK, await Get(person.Client, "/settings/accounts"));
        var settings = await person.Client.GetPage("/settings");
        Assert.Contains("/settings/log", settings);
        Assert.DoesNotContain("/settings/roles", settings);

        Assert.Equal(HttpStatusCode.Redirect, await SetRoles(app.Client, person.Id, log));
        Assert.Equal(HttpStatusCode.Forbidden, await Get(person.Client, "/settings/accounts"));
        Assert.Equal(HttpStatusCode.Redirect, await Post(app.Client, "/settings/roles/delete", new() { ["id"] = log }));
        Assert.Equal(HttpStatusCode.Forbidden, await Get(person.Client, "/settings/log"));
        Assert.Equal("{}", await GetRoles(person.Id));

        // A second administrator can do the same, also to the first one
        var second = await Add("administrator");
        Assert.Equal(HttpStatusCode.OK, await Get(second.Client, "/scheduletasks"));
        Assert.Contains($"Switch off {App.EMAIL}", await second.Client.GetPage("/settings/accounts"));
        Assert.Equal(HttpStatusCode.Redirect, await SetRoles(app.Client, second.Id));
        Assert.Equal(HttpStatusCode.Forbidden, await Get(second.Client, "/scheduletasks"));
    }

    [Fact]
    public async Task Names_of_roles()
    {
        var name = NewName("role");
        Assert.Equal(HttpStatusCode.Redirect, await SaveRole(app.Client, "", $" {name} ", "InviteOthers", "nothing"));
        foreach (var other in new[] { "", " ", name.ToUpperInvariant(), "support", new string('x', 41) })
            Assert.Equal(HttpStatusCode.OK, await SaveRole(app.Client, "", other));
        Assert.Equal(1L, await app.Database.Get<long>("select count(*) from roles where lower(name) = lower($1)", name));
        Assert.Equal(HttpStatusCode.Redirect, await SaveRole(app.Client, "user", "Everyone"));
        Assert.Equal("User", await app.Database.Get<string>("select name from roles where id = 'user'"));
    }

    [Fact]
    public async Task Links_for_a_new_password_and_unlocking()
    {
        var (support, user) = (await Add("support"), await Add());
        for (var i = 0; i < 5; i++)
            Assert.False(await app.CreateClient().SignIn(user.Email, "wrong"));
        Assert.False(await app.CreateClient().SignIn(user.Email, PASSWORD));
        Assert.Contains($"Unlock {user.Email}", await support.Client.GetPage("/settings/accounts"));
        Assert.Equal(HttpStatusCode.Redirect, await Post(support.Client, "/settings/accounts/unlock", new() { ["id"] = user.Id }));
        Assert.True(await app.CreateClient().SignIn(user.Email, PASSWORD));

        Assert.Contains("no-reset-links", await support.Client.GetPage("/settings/accounts"));
        using var server = new MailServer();
        _ = await app.Client.Post("/settings/email", server.GetSettings());
        _ = await app.Client.Post("/settings/accounts/registration", new() { ["Mode"] = "Closed", ["Address"] = "https://notes.example.com" });
        Assert.Contains($"Email a link for a new password to {user.Email}", await support.Client.GetPage("/settings/accounts"));
        Assert.Equal(HttpStatusCode.Redirect, await Post(support.Client, "/settings/accounts/resetlink", new() { ["id"] = user.Id }));
        await server.WaitForMessages(1);
        var message = Assert.Single(server.Messages);
        Assert.Equal(user.Email, message.To.Mailboxes.Single().Address);
        var link = Regex.Match(message.TextBody!, "/reset-password/\\w+").Value;
        // Only the user sees it
        Assert.DoesNotContain(link, await support.Client.GetPage("/settings/accounts"));
        Assert.DoesNotContain(link, await app.Client.GetPage("/settings/log"));
        Assert.Equal(HttpStatusCode.OK, await Get(app.CreateClient(), link));
        // Not again right away
        Assert.Equal(HttpStatusCode.Redirect, await Post(support.Client, "/settings/accounts/resetlink", new() { ["id"] = user.Id }));
        Assert.Contains("got a link already", await support.Client.GetPage("/settings/accounts"));
        _ = Assert.Single(server.Messages);
        _ = await app.Client.Post("/settings/email", []);
    }

    [Fact]
    public async Task The_log_has_what_was_done_and_stays()
    {
        var (support, user) = (await Add("support"), await Add());
        _ = await Post(support.Client, "/settings/accounts/active", new() { ["id"] = user.Id, ["isActive"] = "false" });

        Assert.Equal($"Switched off the account|{support.Email}|{user.Email}", await app.Database.Get<string>(
            "select concat_ws('|', action, user_email, about) from access_log_entries where about_user_id = $1 order by created_on_utc desc limit 1", user.Id));
        Assert.Equal(1L, await app.Database.Get<long>("select count(*) from access_log_entries where about_user_id = $1 and action = 'Changed the roles of' and details = 'Now: Support'", support.Id));
        var page = await app.Client.GetPage("/settings/log");
        Assert.Contains($"by {support.Email}", page);

        foreach (var sql in new[] { "update access_log_entries set action = ''", "delete from access_log_entries", "truncate access_log_entries" })
            Assert.Contains("can't be changed", (await Assert.ThrowsAsync<PostgresException>(() => app.Database.Execute(sql))).MessageText);
        Assert.Equal(HttpStatusCode.OK, await Get(app.Client, "/settings/log?page=-1"));
        Assert.Equal(HttpStatusCode.OK, await Get(app.Client, "/settings/log?page=2000000000"));
    }
}
