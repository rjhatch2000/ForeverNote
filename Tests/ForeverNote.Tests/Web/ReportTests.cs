using ForeverNote.Tests.Infrastructure;
using System.Net;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// The counts of everyone, and who can see them. Has its own app with the scheduler, because the counts are of everyone.
/// </summary>
public class ReportTests(OwnAppWithTasks app) : IClassFixture<OwnAppWithTasks>
{
    private async Task<(Client Client, string Email, string Id)> Add(params string[] roleIds)
    {
        var email = $"{NewName("p").Replace(" ", "")}@example.com";
        var client = await app.AddUser(email);
        var id = (await app.Database.Get<string>("select id from users where email = $1", email))!;
        if (roleIds.Length > 0)
        {
            using var response = await app.Client.Post("/settings/accounts/roles", new() { ["id"] = id }, extra: [.. roleIds.Select(x => ("roleIds", x))]);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        }
        return (client, email, id);
    }

    // Like the button on the page of the administrator
    private async Task Count()
    {
        const string SELECT = "select {0} from schedule_tasks where type like '%CountUsage%'";
        // It also runs by itself after the start
        await WaitFor(() => app.Database.Get<bool>("select exists (" + string.Format(SELECT, 1) + " and last_success_utc is not null)"), seconds: 30);
        var before = await app.Database.Get<DateTime>(string.Format(SELECT, "last_success_utc"));
        _ = await app.Client.Post("/scheduletasks/run", new() { ["taskId"] = (await app.Database.Get<string>(string.Format(SELECT, "id")))! });
        await WaitFor(async () => await app.Database.Get<DateTime>(string.Format(SELECT, "last_success_utc")) > before);
    }

    private Task<string?> GetCounts(string id) =>
        app.Database.Get<string>("select string_agg(concat_ws(' ', notebooks, notes, projects, tasks), ', ' order by day) from usage_counts where user_id = $1", id);

    private Task AddDay(string id, int daysAgo, int notes) => app.Database.Execute(
        "insert into usage_counts (id, day, user_id, notebooks, notes, projects, tasks, created_on_utc, updated_on_utc) values (gen_random_uuid()::text, (now() at time zone 'utc')::date - $2, $1, 0, $3, 0, 0, now(), now())",
        id, daysAgo, notes);

    [Fact]
    public async Task Counts_what_is_not_in_the_trash()
    {
        var id = (await app.Database.Get<string>("select id from users where email = $1", App.EMAIL))!;
        await Count();
        var start = (await GetCounts(id))!.Split(' ').Select(int.Parse).ToArray();

        _ = await app.AddNotebook(NewName());
        _ = await app.AddNote(NewName());
        _ = await app.TrashNote(await app.AddNote(NewName()));
        var project = await app.AddProject(NewName());
        var done = await app.AddTask(NewName(), project);
        await app.SetTask(done, "setdone", "isDone", "true");
        _ = await app.AddTask(NewName());
        _ = await app.Client.Post("/projects/tasks/delete", new() { ["id"] = await app.AddTask(NewName()) }, "/tasks");
        // With what is in it, also deeper
        var trashed = await app.AddProject(NewName());
        var inside = await app.AddProject(NewName(), new() { ["parentId"] = trashed });
        _ = await app.AddTask(NewName(), inside);
        _ = await app.Client.Post("/projects/delete", new() { ["id"] = trashed }, $"/projects/{trashed}");

        // Again on the same day replaces the count
        await Count();
        Assert.Equal($"{start[0] + 1} {start[1] + 1} {start[2] + 1} {start[3] + 2}", await GetCounts(id));
    }

    [Fact]
    public async Task Measures_older_images_and_recordings()
    {
        var note = await app.AddNote(NewName());
        var image = CreateImage(30, 20);
        _ = await app.Client.PostFile($"/notes/images/{note}", "file", image, "a.png");
        var recording = await app.AddRecording(note, NewName());
        var size = await app.Database.Get<long>("select size from note_recordings where id = $1", recording);
        Assert.True(size > 1000);
        await app.Database.Execute("update pictures set size = null where object_id = $1", note);
        await app.Database.Execute("update note_recordings set size = null where id = $1", recording);

        await Count();
        await WaitFor(() => app.Database.Get<bool>("select size is not null from note_recordings where id = $1", recording));
        Assert.Equal(image.Length, await app.Database.Get<long>("select size from pictures where object_id = $1", note));
        Assert.Equal(size, await app.Database.Get<long>("select size from note_recordings where id = $1", recording));
    }

    [Fact]
    public async Task Who_sees_what()
    {
        var plain = await Add();
        var reporting = await Add("reporting");
        var support = await Add("support");
        _ = await Add();
        var (_, email, id) = await Add();
        await Count();
        await AddDay(id, 10, 7);

        Assert.DoesNotContain("href=\"/reports", await plain.Client.GetPage("/"), StringComparison.OrdinalIgnoreCase);
        foreach (var url in new[] { "/reports", $"/reports/accounts/{plain.Id}" })
        {
            using var response = await plain.Client.Get(url);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        // Only totals, and not of the day with one account
        var totals = await reporting.Client.GetPage("/reports");
        Assert.Contains("href=\"/reports", await reporting.Client.GetPage("/"), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("data-measure=\"accounts\"", totals);
        Assert.DoesNotContain("report-accounts", totals);
        Assert.DoesNotContain(email, totals);
        _ = Assert.Single(Regex.Matches(totals, "<th scope=\"row\""));
        using (var response = await reporting.Client.Get($"/reports/accounts/{id}"))
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        foreach (var client in new[] { support.Client, app.Client })
        {
            var page = await client.GetPage("/reports?order=Notes");
            Assert.Contains($"data-account-id=\"{id}\"", page);
            Assert.Contains(email, page);
            var account = await client.GetPage($"/reports/accounts/{id}");
            Assert.Contains(email, account);
            Assert.DoesNotContain("data-measure=\"accounts\"", account);
            // From 7 notes to none
            Assert.Matches("data-measure=\"notes\"[\\s\\S]*?report-change\">-7<", account);
        }
        using var missing = await app.Client.Get("/reports/accounts/nobody");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Periods_and_pages()
    {
        var (_, email, id) = await Add();
        await Count();
        await AddDay(id, 60, 3);
        await AddDay(id, 400, 5);
        async Task<int> GetDays(int days) => Regex.Count(await app.Client.GetPage($"/reports/accounts/{id}?days={days}"), "<th scope=\"row\"");
        Assert.Equal(1, await GetDays(30));
        Assert.Equal(2, await GetDays(90));
        Assert.Equal(2, await GetDays(365));
        Assert.Equal(3, await GetDays(0));
        // Something else is 30 days
        Assert.Equal(1, await GetDays(-5));

        Assert.Contains(email, await app.Client.GetPage("/reports?days=0&page=1"));
        Assert.DoesNotContain("report-accounts", await app.Client.GetPage("/reports?page=2"));
    }
}
