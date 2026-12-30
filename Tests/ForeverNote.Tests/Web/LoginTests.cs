using ForeverNote.Tests.Infrastructure;
using System.Net;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

using System.Text.RegularExpressions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// Has its own app, because a new password ends all logins
/// </summary>
public class LoginTests(OwnApp app) : IClassFixture<OwnApp>
{
    [Fact]
    public async Task Pages_need_a_login()
    {
        using var visitor = app.CreateClient();
        foreach (var url in new[] { "/", "/notes", "/notebooks", "/pinned", "/recent", "/search?q=a", "/tags", "/tasks", "/projects", "/projects/new", "/projects/tasks/x", "/projects/import", "/tasks/daily", "/tasks/waiting", "/tasks/grid", "/tasks/time", "/tasks/review", "/tasks/rewards", "/tasks/board", "/print/note/x", "/print/project/x", "/print/tasks", "/print/daily", "/hat", "/hat/coin", "/hat/bingo", "/print/bingo", "/trash", "/settings", "/settings/api-keys", "/settings/accounts", "/settings/invitations", "/scheduletasks", "/Notes/Export", "/Account/ChangePassword" })
        {
            using var response = await visitor.Get(url);
            Assert.True(response.StatusCode == HttpStatusCode.Redirect, $"{url} gave {response.StatusCode}");
            Assert.Contains("/login", response.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
        }
        _ = await visitor.GetPage("/login");
    }

    [Fact]
    public async Task Changes_need_the_token_of_a_form()
    {
        using var client = await app.SignIn();
        foreach (var url in new[] { "/Notes/Save", "/Notes/Delete", "/Notebooks/DeleteNotebook", "/trash/Empty", "/projects/save", "/projects/delete", "/projects/tasks/add", "/projects/tasks/setdone", "/tasks/grid/change", "/tasks/grid/rows", "/tasks/grid/undo", "/tasks/review/finish", "/tasks/rewards/save", "/tasks/rewards/stop", "/tasks/board/move", "/tasks/board/add", "/tasks/board/undo", "/projects/import", "/projects/tasks/movedaily", "/projects/tasks/stopwaiting", "/hat/done", "/hat/draw", "/hat/bingo/new", "/hat/bingo/done", "/hat/bingo/take", "/settings", "/settings/api-keys", "/settings/accounts", "/settings/accounts/active", "/settings/accounts/password", "/settings/accounts/registration", "/settings/accounts/approve", "/settings/accounts/decline", "/settings/accounts/inviting", "/settings/invitations", "/settings/invitations/cancel", "/register", "/invitation/x", "/Login/SendResetLink", "/reset-password/x" })
        {
            using var response = await client.Http.PostAsync(url, new FormUrlEncodedContent([]), TestContext.Current.CancellationToken);
            Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{url} gave {response.StatusCode}");
        }
    }

    // One test, because each step needs the password of the one before
    [Fact]
    public async Task Passwords()
    {
        Assert.DoesNotContain(App.PASSWORD, await app.Database.Get<string>("select password from users"));
        using var client = await app.SignIn();
        using var otherDevice = await app.SignIn();

        // Change it
        const string CHANGED = "another-password";
        _ = await client.Post("/Account/ChangePassword", new() { ["CurrentPassword"] = "wrong", ["NewPassword"] = CHANGED, ["ConfirmPassword"] = CHANGED });
        Assert.True(await app.CreateClient().SignIn(App.EMAIL, App.PASSWORD));
        _ = await client.Post("/Account/ChangePassword", new() { ["CurrentPassword"] = App.PASSWORD, ["NewPassword"] = CHANGED, ["ConfirmPassword"] = CHANGED });
        _ = await client.GetPage("/notes");
        using (var response = await otherDevice.Get("/notes"))
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.False(await app.CreateClient().SignIn(App.EMAIL, App.PASSWORD));
        Assert.True(await app.CreateClient().SignIn(App.EMAIL, CHANGED));

        // Forget it. Enough wrong ones block the login, also with the right one.
        for (var i = 0; i < 5; i++)
            Assert.False(await app.CreateClient().SignIn(App.EMAIL, "wrong"));
        Assert.False(await app.CreateClient().SignIn(App.EMAIL, CHANGED));

        const string RESET = "a-third-password";
        using var visitor = app.CreateClient();
        _ = await visitor.Post("/Login/CreateResetCode", [], tokenPage: "/Login/ForgotPassword");
        var file = Path.Combine(app.Folder, "App_Data", "PasswordReset.txt");
        var code = Regex.Match(await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken), @"Code:\s+(\S+)").Groups[1].Value;
        async Task<HttpStatusCode> Reset(string value)
        {
            using var response = await visitor.Post("/Login/ResetPassword",
                new() { ["Code"] = value, ["Email"] = App.EMAIL, ["NewPassword"] = RESET, ["ConfirmPassword"] = RESET });
            return response.StatusCode;
        }
        Assert.Equal(HttpStatusCode.OK, await Reset("AAAA-AAAA-AAAA"));
        Assert.Equal(HttpStatusCode.Redirect, await Reset(code.ToLowerInvariant()));
        Assert.True(await app.CreateClient().SignIn(App.EMAIL, RESET));
        // Once
        Assert.Equal(HttpStatusCode.OK, await Reset(code));
        Assert.False(File.Exists(file));
    }
}
