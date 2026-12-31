using ForeverNote.Tests.Infrastructure;
using System.Net;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// Has its own app, because the first user has to be the only administrator
/// </summary>
public class AccountDeletionTests(OwnApp app) : IClassFixture<OwnApp>
{
    private const string PASSWORD = "password-of-another";

    private sealed record Person(Client Client, string Email, string Id, string FileId);

    /// <summary>Someone with something in many tables</summary>
    private async Task<Person> Add()
    {
        var email = $"{NewName("d").Replace(" ", "")}@example.com";
        var client = await app.AddUser(email);
        var id = (await app.Database.Get<string>("select id from users where email = $1", email))!;
        using (var created = await client.Post("/Notes/CreateNoteFromModal", new() { ["Title"] = "note", ["Body"] = "text" }))
        {
            var note = created.Headers.Location!.ToString().Split('/').Last();
            _ = await client.PostFile($"/notes/files/{note}", "file", [1, 2, 3], "a.txt");
            _ = await client.PostFile($"/notes/images/{note}", "file", CreateImage(30, 20), "a.png");
            _ = await client.PostFile($"/notes/recordings/{note}", "file", CreateRecording(), "recording", new() { ["title"] = "r", ["duration"] = "5" });
        }
        _ = await client.Post("/projects/save", new() { ["name"] = "project" });
        _ = await client.Post("/projects/tasks/add", new() { ["titles"] = "task" });
        _ = await client.Post("/hat/save", new() { ["name"] = "hat" });
        _ = await client.Post("/settings/api-keys", new() { ["Name"] = "key", ["HasFullAccess"] = "true" });
        await app.Database.Execute("""
            insert into usage_counts (id, day, user_id, notebooks, notes, projects, tasks, created_on_utc, updated_on_utc)
            select gen_random_uuid()::text, (now() at time zone 'utc')::date - x, $1, 1, 1, 1, 1, now(), now() from generate_series(0, 1) x
            """, id);
        await app.Database.Execute("insert into password_resets (id, code_hash, user_id, expires_on_utc, created_on_utc, updated_on_utc) values (gen_random_uuid()::text, 'x', $1, now(), now(), now())", id);
        return new(client, email, id, (await app.Database.Get<string>("select id from note_files where user_id = $1", id))!);
    }

    private static async Task<HttpStatusCode> Post(Client client, string url, Dictionary<string, string> fields)
    {
        using var response = await client.Post(url, fields);
        return response.StatusCode;
    }

    /// <summary>How many rows each table has of someone, like "notes 1, projects 1"</summary>
    private async Task<string> GetRows(string userId)
    {
        var tables = (await app.Database.Get<string>("select string_agg(table_name, ' ' order by table_name) from information_schema.columns where table_schema = 'public' and column_name = 'user_id'"))!.Split(' ');
        var counts = new List<string>();
        foreach (var table in tables)
        {
            if (await app.Database.Get<long>($"select count(*) from {table} where user_id = $1", userId) is > 0 and var count)
                counts.Add($"{table} {count}");
        }
        return string.Join(", ", counts);
    }

    private string GetFile(string id, bool isDeleted) => Path.Combine(app.GetFilesFolder(), isDeleted ? "Deleted" : "", id);

    [Fact]
    public async Task Someone_deletes_their_own_account()
    {
        var person = await Add();
        var other = await Add();
        var otherRows = await GetRows(other.Id);
        var rows = await GetRows(person.Id);
        foreach (var table in new[] { "api_keys", "hats", "note_files", "note_recordings", "notebooks", "notes", "password_resets", "pictures", "project_tasks", "projects", "usage_counts 2" })
            Assert.Contains(table, rows);
        using var elsewhere = app.CreateClient();
        Assert.True(await elsewhere.SignIn(person.Email, PASSWORD));
        var key = Regex.Match(await person.Client.GetPage("/settings/api-keys"), "value=\"(fn_[A-Za-z0-9]{43})\"").Groups[1].Value;
        using (var response = await Client.Api(app.Address, HttpMethod.Get, "/api/Note/GetNotes", key))
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(File.Exists(GetFile(person.FileId, isDeleted: false)));
        Assert.Contains("/Account/Delete", await person.Client.GetPage("/settings"));

        // Not without the password
        foreach (var password in new[] { "", "wrong" })
            Assert.Equal(HttpStatusCode.OK, await Post(person.Client, "/Account/Delete", new() { ["Password"] = password }));
        Assert.Equal(rows, await GetRows(person.Id));

        Assert.Equal(HttpStatusCode.Redirect, await Post(person.Client, "/Account/Delete", new() { ["Password"] = PASSWORD }));
        Assert.Contains("Your account was deleted.", await person.Client.GetPage("/login"));

        // Only the count of yesterday, and what the log says
        Assert.Equal("access_log_entries 1, usage_counts 1", await GetRows(person.Id));
        Assert.Equal(person.Email, await app.Database.Get<string>("select user_email from access_log_entries where user_id = $1 and action = 'Deleted their own account'", person.Id));
        Assert.Equal(0L, await app.Database.Get<long>("select count(*) from users where id = $1 or email = $2", person.Id, person.Email));
        Assert.Equal(0L, await app.Database.Get<long>("select count(*) from invitations where email = $1", person.Email));
        Assert.False(File.Exists(GetFile(person.FileId, isDeleted: false)));
        Assert.True(File.Exists(GetFile(person.FileId, isDeleted: true)));

        // Every way in is closed
        foreach (var client in new[] { person.Client, elsewhere })
        {
            using var response = await client.Get("/notes");
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        }
        using (var visitor = app.CreateClient())
            Assert.False(await visitor.SignIn(person.Email, PASSWORD));
        using (var response = await Client.Api(app.Address, HttpMethod.Get, "/api/Note/GetNotes", key))
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        // Nothing of the others, and the same address can come back as someone new
        Assert.Equal(otherRows, await GetRows(other.Id));
        Assert.True(File.Exists(GetFile(other.FileId, isDeleted: false)));
        using var again = await app.AddUser(person.Email);
        Assert.NotEqual(person.Id, await app.Database.Get<string>("select id from users where email = $1", person.Email));
    }

    [Fact]
    public async Task An_administrator_deletes_an_account_that_is_off()
    {
        var person = await Add();
        var support = await Add();
        await app.Database.Execute("update users set role_ids = '{support}' where id = $1", support.Id);
        var rows = await GetRows(person.Id);
        Dictionary<string, string> fields = new() { ["id"] = person.Id };

        // Not while it is on, and not by who only manages accounts
        Assert.DoesNotContain($"Delete {person.Email}", await app.Client.GetPage("/settings/accounts"));
        Assert.Equal(HttpStatusCode.Redirect, await Post(app.Client, "/settings/accounts/delete", fields));
        Assert.Contains("Switch the account off first.", await app.Client.GetPage("/settings/accounts"));
        Assert.Equal(HttpStatusCode.Redirect, await Post(app.Client, "/settings/accounts/active", new() { ["id"] = person.Id, ["isActive"] = "false" }));
        Assert.DoesNotContain($"Delete {person.Email}", await support.Client.GetPage("/settings/accounts"));
        Assert.Equal(HttpStatusCode.NotFound, await Post(support.Client, "/settings/accounts/delete", fields));
        Assert.Equal(HttpStatusCode.Forbidden, await Post(await app.AddUser($"{NewName("n").Replace(" ", "")}@example.com"), "/settings/accounts/delete", fields));
        Assert.Equal(rows, await GetRows(person.Id));

        Assert.Contains($"Delete {person.Email}", await app.Client.GetPage("/settings/accounts"));
        Assert.Equal(HttpStatusCode.Redirect, await Post(app.Client, "/settings/accounts/delete", fields));
        Assert.Equal("usage_counts 1", await GetRows(person.Id));
        Assert.Equal(App.EMAIL, await app.Database.Get<string>("select user_email from access_log_entries where about_user_id = $1 and action = 'Deleted the account'", person.Id));
        Assert.True(File.Exists(GetFile(person.FileId, isDeleted: true)));
        Assert.Equal(HttpStatusCode.NotFound, await Post(app.Client, "/settings/accounts/delete", fields));
    }

    [Fact]
    public async Task The_only_administrator_stays()
    {
        Assert.Contains("id=\"only-administrator\"", await app.Client.GetPage("/Account/Delete"));
        Assert.Equal(HttpStatusCode.OK, await Post(app.Client, "/Account/Delete", new() { ["Password"] = App.PASSWORD }));
        var id = (await app.Database.Get<string>("select id from users where email = $1", App.EMAIL))!;
        // Not with the own button for the others either
        Assert.Equal(HttpStatusCode.NotFound, await Post(app.Client, "/settings/accounts/delete", new() { ["id"] = id }));
        Assert.NotNull(await app.Database.Get<string>("select id from users where id = $1", id));

        // One of two can go
        var second = await Add();
        await app.Database.Execute("update users set role_ids = '{administrator}' where id = $1", second.Id);
        Assert.DoesNotContain("id=\"only-administrator\"", await app.Client.GetPage("/Account/Delete"));
        Assert.Equal(HttpStatusCode.Redirect, await Post(second.Client, "/Account/Delete", new() { ["Password"] = PASSWORD }));
        Assert.Contains("id=\"only-administrator\"", await app.Client.GetPage("/Account/Delete"));
    }
}
