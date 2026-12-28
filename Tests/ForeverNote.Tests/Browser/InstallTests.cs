using ForeverNote.Core.Data.Postgres;
using ForeverNote.Services.Users;
using ForeverNote.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Net;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

public class InstallTests(Infrastructure.Browser browser)
{
    private const string EMAIL = "me@example.org";
    private const string PASSWORD = "my-own-password";

    private static string GetSettings(App app) => Path.Combine(app.Folder, "App_Data", "Settings.cfg");

    private static async Task FillDatabase(TestPage page, App app, string? database = null)
    {
        var connection = new NpgsqlConnectionStringBuilder(app.Database.ConnectionString);
        await page.Locate("#Host").FillAsync(connection.Host!);
        await page.Locate("#Port").FillAsync($"{connection.Port}");
        await page.Locate("#Database").FillAsync(database ?? connection.Database!);
        await page.Locate("#DatabaseUser").FillAsync(connection.Username!);
        await page.Locate("#DatabasePassword").FillAsync(connection.Password!);
    }

    private static async Task FillAccount(TestPage page, string email = EMAIL)
    {
        await page.Locate("#Email").FillAsync(email);
        await page.Locate("#Password").FillAsync(PASSWORD);
        await page.Locate("#ConfirmPassword").FillAsync(PASSWORD);
    }

    private static Task SetUp(TestPage page) => page.Locate("button[type=submit]").ClickAsync();

    private static Task ExpectError(TestPage page, string field, string text) =>
        Expect(page.Locate($"[data-valmsg-for={field}]")).ToContainTextAsync(text);

    [Fact]
    public async Task Set_up_a_new_app()
    {
        await using var app = await NewApp.Create();
        await using var page = await browser.Open(app, "/notes", isSignedIn: false);

        // What is wrong is next to its field, and what was typed stays
        await FillDatabase(page, app);
        await SetUp(page);
        await ExpectError(page, "Email", "email address");
        await ExpectError(page, "Password", "at least 8");
        await FillAccount(page);
        await page.Locate("#ConfirmPassword").FillAsync("something else");
        await SetUp(page);
        await ExpectError(page, "ConfirmPassword", "not the same");
        await FillAccount(page);
        await page.Locate("#DatabasePassword").FillAsync("wrong");
        await SetUp(page);
        await ExpectError(page, "DatabasePassword", "doesn't accept");
        await FillDatabase(page, app);
        await page.Locate("#Port").FillAsync("1");
        await SetUp(page);
        await ExpectError(page, "Host", "can't be reached");
        Assert.False(File.Exists(GetSettings(app)));
        Assert.Equal(0L, await app.Database.Get<long>("select count(*) from information_schema.tables where table_schema = 'public'"));

        await FillDatabase(page, app);
        await SetUp(page);

        // The real app starts by itself
        await page.Page.WaitForURLAsync("**/login", new() { Timeout = 30_000 });
        await page.Locate("#Email").FillAsync(EMAIL);
        await page.Locate("#Password").FillAsync(PASSWORD);
        await page.Locate("button[type=submit]").ClickAsync();
        await Expect(page.Locate("h2").First).ToHaveTextAsync("Home");
        await Expect(page.Locate("#import-hint a")).ToHaveAttributeAsync("href", "/Notes/Import");
        Assert.Equal(1L, await app.Database.Get<long>("select count(*) from users"));

        // And there is no way back to the page
        using var client = app.CreateClient();
        Assert.True(await client.SignIn(EMAIL, PASSWORD));
        using var install = await client.Get("/install");
        Assert.Equal(HttpStatusCode.NotFound, install.StatusCode);
    }

    [Fact]
    public async Task A_database_with_an_account_keeps_it()
    {
        await using var app = await NewApp.Create();
        await using (var context = new ForeverNoteDbContext(new DbContextOptionsBuilder<ForeverNoteDbContext>().UseNpgsql(app.Database.ConnectionString).Options))
        {
            await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
            _ = context.Add(FirstUser.Create("old@example.org", "the-old-password"));
            _ = await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
        await using var page = await browser.Open(app, "/", isSignedIn: false);
        await FillDatabase(page, app);

        await SetUp(page);

        await Expect(page.Locate("main")).ToContainTextAsync("old@example.org");
        await page.Locate("a.btn").ClickAsync(new() { Timeout = 30_000 });
        await page.Page.WaitForURLAsync("**/login");
        using var client = app.CreateClient();
        Assert.True(await client.SignIn("old@example.org", "the-old-password"));
        Assert.Equal(1L, await app.Database.Get<long>("select count(*) from users"));
    }

    [Fact]
    public async Task A_database_of_another_program_is_refused()
    {
        await using var app = await NewApp.Create();
        await app.Database.Execute("create table orders (id int)");
        await using var page = await browser.Open(app, "/", isSignedIn: false);
        await FillDatabase(page, app);
        await FillAccount(page);

        await SetUp(page);

        await ExpectError(page, "Database", "another program");
        Assert.False(File.Exists(GetSettings(app)));
        Assert.Equal(1L, await app.Database.Get<long>("select count(*) from information_schema.tables where table_schema = 'public'"));
    }

    [Fact]
    public async Task A_database_that_does_not_exist_is_made()
    {
        await using var app = await NewApp.Create();
        var name = app.Database.Name + "_new";
        await using var page = await browser.Open(app, "/", isSignedIn: false);
        await FillDatabase(page, app, name);
        await FillAccount(page);
        try
        {
            await SetUp(page);

            await page.Page.WaitForURLAsync("**/login", new() { Timeout = 30_000 });
            using var client = app.CreateClient();
            Assert.True(await client.SignIn(EMAIL, PASSWORD));
        }
        finally
        {
            await app.Database.Execute($"drop database if exists {name} with (force)");
        }
    }

    [Fact]
    public async Task Only_this_computer_can_open_the_page()
    {
        await using var app = await NewApp.Create();
        _ = await app.Client.GetPage("/");

        // Another website that lets its name point to this computer
        using var request = new HttpRequestMessage(HttpMethod.Get, "/");
        request.Headers.Host = "example.org";
        using var otherName = await app.Client.Http.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, otherName.StatusCode);

        // A form on another website doesn't have the token
        using var form = await app.Client.Http.PostAsync("/", new FormUrlEncodedContent([new("Email", EMAIL)]), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, form.StatusCode);
    }

    [Theory]
    [InlineData(320, 568)]
    [InlineData(844, 390)]
    [InlineData(1300, 900)]
    public async Task The_page_fits(int width, int height)
    {
        await using var app = await NewApp.Create();
        await using var page = await browser.Open(app, "/", new Screen(width, height, IsTouch: width < 1000), isSignedIn: false);

        await page.AssertFits();
        await page.AssertInScreen(page.Locate("h1"));
        await page.AssertInScreen(page.Locate("button[type=submit]"));
    }
}
