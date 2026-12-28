using ForeverNote.Tests.Infrastructure;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// The import of Tasks in a Hat. Has its own app, because it counts what is there.
/// </summary>
public class TaskImportTests(OwnApp app) : IClassFixture<OwnApp>
{
    private async Task<string> Import(byte[] content, bool isCheck = false, bool isReplacing = false)
    {
        using var response = await app.Client.PostFile("/projects/import", "file", content, "Results.csv",
            new() { ["isCheck"] = isCheck.ToString(), ["isReplacing"] = isReplacing.ToString(), ["timeZone"] = "UTC" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return WebUtility.HtmlDecode(Regex.Replace(await response.Content.ReadAsStringAsync(), "\\s+", " "));
    }

    private Task<string?> GetTask(string title, string columns) => app.Database.Get<string>($"select concat_ws('|', {columns}) from project_tasks where title = $1", title);

    private Task<long> Count(string table) => app.Database.Get<long>($"select count(*) from {table}");

    [Fact]
    public async Task What_the_query_makes_is_imported()
    {
        // The output of SQL Server 2016, except for the names
        var (project, mow, water) = (NewName("garden") + " \"é\" 🌱", NewName("mow"), NewName("water"));
        var text = """
            {"table":"Project","row":{"Id":"20000000-0000-0000-0000-000000000001","UserId":"10000000-0000-0000-0000-000000000001","IsReward":true,"Deleted":false,"PriorityId":"40000000-0000-0000-0000-000000000001","Title":"PROJECT","Description":"Line 1\r\nLine 2","CreatedOnUtc":"2024-01-02T03:04:05.1230000","UpdatedOnUtc":"2024-01-03T00:00:00"}}
            {"table":"TaskItem","row":{"Id":"30000000-0000-0000-0000-000000000001","UserId":"10000000-0000-0000-0000-000000000001","ProjectId":"20000000-0000-0000-0000-000000000001","Title":"MOW\r\n","Description":"","IsRecurring":true,"RecurringCooldownTimeframeId":5,"RecurringCooldownTimeAmount":2,"EffortId":"50000000-0000-0000-0000-000000000001","PriorityId":"40000000-0000-0000-0000-000000000001","IsCompleted":false,"IsReward":false,"IsToDo":true,"IsWaitingOn":false,"IsDailyTask":false,"Deleted":false,"DailyTaskSortOrder":0,"IsScheduledTask":false,"CompletedDate":null,"DueDate":"2027-02-03T00:00:00","CreatedOnUtc":"2024-02-02T00:00:00","UpdatedOnUtc":"2024-02-03T00:00:00"}}
            {"table":"TaskItem","row":{"Id":"30000000-0000-0000-0000-000000000002","UserId":"10000000-0000-0000-0000-000000000001","ProjectId":"20000000-0000-0000-0000-000000000001","Title":"WATER","Description":null,"IsRecurring":false,"RecurringCooldownTimeframeId":null,"RecurringCooldownTimeAmount":0,"EffortId":null,"PriorityId":null,"IsCompleted":false,"IsReward":false,"IsToDo":false,"IsWaitingOn":false,"IsDailyTask":true,"Deleted":false,"DailyTaskSortOrder":3,"IsScheduledTask":false,"CompletedDate":null,"DueDate":null,"CreatedOnUtc":"2024-02-02T00:00:00","UpdatedOnUtc":"2024-02-03T00:00:00"}}
            {"table":"Priority","row":{"Id":"40000000-0000-0000-0000-000000000001","UserId":null,"SortOrder":3,"Title":"Now"}}
            {"table":"Effort","row":{"Id":"50000000-0000-0000-0000-000000000001","UserId":null,"SortOrder":2,"Title":"xs"}}
            {"table":"RecurringTaskHistory","row":{"Id":"5AC84897-4943-453D-821C-F4D8D5F88DCB","UserId":"10000000-0000-0000-0000-000000000001","TaskItemId":"30000000-0000-0000-0000-000000000001","CompletedOnUtc":"2020-12-01T10:00:00"}}
            {"table":"DailyTask","row":{"Id":"DF0F4E9E-0040-4112-A4ED-21D97A299CAB","UserId":"10000000-0000-0000-0000-000000000001","DateFactId":5,"TaskItemId":"30000000-0000-0000-0000-000000000002","IsCompleted":true,"CompletedDateTime":null,"DateValue":"2020-12-20T00:00:00"}}
            {"table":"Hat","row":{"Id":"60000000-0000-0000-0000-000000000001","UserId":"10000000-0000-0000-0000-000000000001","Title":"Quick","CompletedStatusId":0,"RecurringStatusId":-1,"RewardStatusId":0,"ToDoStatusId":1,"SelectedTaskItemId":"30000000-0000-0000-0000-000000000001","TaskCount":1,"CreatedOnUtc":"2024-01-01T00:00:00","UpdatedOnUtc":"2024-01-01T00:00:00"}}
            {"table":"HatEffort","row":{"HatId":"60000000-0000-0000-0000-000000000001","EffortId":"50000000-0000-0000-0000-000000000001"}}
            {"table":"HatPriority","row":{"HatId":"60000000-0000-0000-0000-000000000001","PriorityId":"40000000-0000-0000-0000-000000000001"}}
            {"table":"End","row":{"Count":10}}
            """.Replace("PROJECT", project.Replace("\"", "\\\"")).Replace("MOW", mow).Replace("WATER", water);
        var content = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(text)).ToArray();

        var taskCount = await Count("project_tasks");
        Assert.Contains("Add: 1 project, 2 tasks, 1 hat", await Import(content, isCheck: true));
        Assert.Equal(taskCount, await Count("project_tasks"));

        var result = await Import(content);
        Assert.Contains("Import finished", result);
        Assert.Contains("2 times that", result);
        Assert.Equal("Line 1\r\nLine 2|2|true|0|2024-01-02", await app.Database.Get<string>(
            "select concat_ws('|', description, priority, is_reward::text, status, created_on_utc::date) from projects where name = $1", project));
        Assert.Equal("2w|2|2|true|2027-02-03|2024-02-02", await GetTask(mow, "repeat, priority, effort, is_to_do::text, due_on, completed_on_utc, created_on_utc::date"));
        Assert.Equal("on0123456|0|1", await GetTask(water, "repeat, priority, daily_order, completed_on_utc"));
        Assert.Equal("{2}|{2}|true|false", await app.Database.Get<string>(
            "select concat_ws('|', priorities::text, efforts::text, is_to_do::text, is_reward::text, is_repeating::text) from hats where name = 'Quick'"));
        var id = await GetTask(mow, "id");
        Assert.Contains("Done 1 time<", await app.Client.GetPage($"/projects/tasks/{id}"));
        Assert.Equal(id, await app.Database.Get<string>("select task_id from hats where name = 'Quick'"));

        // A second time
        result = await Import(content);
        Assert.Contains("There is nothing new in this file", result);
        Assert.Contains("Already here: 4", result);
        Assert.Equal(taskCount + 2, await Count("project_tasks"));
    }

    [Fact]
    public async Task Other_ways_to_save_the_file()
    {
        var export = new HatExport();
        var title = NewName("a \"quoted\" é,");
        _ = export.Add("TaskItem", new { Title = title });

        // With quotes, the name of the column, and in UTF-16
        var quoted = "Line\r\n" + string.Join("\r\n", export.Text.Split("\r\n").Select(x => $"\"{x.Replace("\"", "\"\"")}\"")) + "\r\n\r\n";
        Assert.Contains("Added: 0 projects, 1 task,", await Import([.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes(quoted)]));
        Assert.NotEqual("", await GetTask(title, "id"));
    }

    [Fact]
    public async Task Files_that_are_not_complete()
    {
        var export = new HatExport();
        _ = export.Add("TaskItem", new { Title = "é" + new string('x', 100) });
        _ = export.Add("TaskItem", new { Title = "b" });
        var taskCount = await Count("project_tasks");
        var lines = export.Text.Split("\r\n");

        async Task Fails(string expected, byte[] content) => Assert.Contains(expected, await Import(content));
        await Fails("nothing in this file", []);
        await Fails("not an export", Encoding.UTF8.GetBytes("Name,Price\r\nx,1"));
        await Fails("not an export", [0x50, 0x4B, 3, 4]);
        await Fails("The end of this file is missing", Encoding.UTF8.GetBytes(string.Join("\n", lines[..2])));
        await Fails("has 1 rows, but the export had 2", Encoding.UTF8.GetBytes(string.Join("\n", lines[1..])));
        await Fails("Line 2 of this file is not complete", Encoding.UTF8.GetBytes($"{lines[0]}\n{lines[1][..30]}\n{lines[2]}"));
        await Fails("encoding UTF-8", Encoding.Latin1.GetBytes(Regex.Unescape(export.Text)));
        Assert.Equal(taskCount, await Count("project_tasks"));
    }

    [Fact]
    public async Task What_was_done_there()
    {
        var export = new HatExport();
        var (once, rests, back, stopped, daily, late) = (NewName("once"), NewName("rests"), NewName("back"), NewName("stopped"), NewName("daily"), NewName("late"));
        var now = DateTime.UtcNow;
        void Done(Guid id, DateTime time) => export.Add("RecurringTaskHistory", new { TaskItemId = id, CompletedOnUtc = time.ToString("s") });

        _ = export.Add("TaskItem", new { Title = once, IsCompleted = true, CompletedDate = "2025-05-06T07:08:09" });
        Done(export.Add("TaskItem", new { Title = rests, IsRecurring = true, RecurringCooldownTimeframeId = 5, RecurringCooldownTimeAmount = 1 }), now.AddDays(-1));
        Done(export.Add("TaskItem", new { Title = back, IsRecurring = true, RecurringCooldownTimeframeId = 4, RecurringCooldownTimeAmount = 1 }), now.AddDays(-3));
        Done(export.Add("TaskItem", new { Title = stopped, IsRecurring = true, IsCompleted = true, UpdatedOnUtc = "2025-01-01T00:00:00", RecurringCooldownTimeframeId = 4, RecurringCooldownTimeAmount = 1 }), now.AddDays(-3));
        Done(export.Add("TaskItem", new { Title = late, IsRecurring = true, DueDate = "2020-01-31T00:00:00", RecurringCooldownTimeframeId = 6, RecurringCooldownTimeAmount = 1 }), now);
        var id = export.Add("TaskItem", new { Title = daily, IsDailyTask = true, IsCompleted = true });
        _ = export.Add("DailyTask", new { TaskItemId = id, IsCompleted = true, CompletedDateTime = now.ToString("s") });
        _ = await Import(export.Content);

        Assert.Equal("2025-05-06 07:08:09", await GetTask(once, "to_char(completed_on_utc at time zone 'UTC', 'YYYY-MM-DD HH24:MI:SS'), repeat, ready_on_utc"));
        Assert.Equal("1w|true", await GetTask(rests, "repeat, (ready_on_utc > now() + interval '5 days')::text"));
        Assert.Equal("1d", await GetTask(back, "repeat, completed_on_utc"));
        // It doesn't come back, but its history is there
        Assert.Equal("true|1", await GetTask(stopped, "(completed_on_utc = '2025-01-01Z')::text, repeat, (select count(*) from task_completions where task_id = project_tasks.id)"));
        Assert.Equal("true|true", await GetTask(late, "(due_on > now())::text, (ready_on_utc > now())::text"));
        Assert.Equal("on0123456|true", await GetTask(daily, "repeat, (ready_on_utc > now())::text"));
    }

    [Fact]
    public async Task What_is_different_here()
    {
        var export = new HatExport();
        var waiting = export.Add("Priority", new { Title = "Waiting" });
        var urgent = export.Add("Priority", new { Title = "urgent" });
        var own = export.Add("Priority", new { Title = "Someday" });
        var titles = Enumerable.Range(0, 8).Select(x => NewName($"t{x}")).ToArray();
        _ = export.Add("TaskItem", new { Title = titles[0], PriorityId = waiting });
        _ = export.Add("TaskItem", new { Title = titles[1], PriorityId = own });
        _ = export.Add("TaskItem", new { Title = titles[2], PriorityId = urgent });
        foreach (var (i, unit, count) in new[] { (3, 2, 90), (4, 4, 120), (5, 0, 0), (6, 3, 99), (7, 7, 500) })
            _ = export.Add("TaskItem", new { Title = titles[i], IsRecurring = true, RecurringCooldownTimeframeId = unit, RecurringCooldownTimeAmount = count });
        var hat = export.Add("Hat", new { Title = "only waiting", CompletedStatusId = 0, RecurringStatusId = -1, RewardStatusId = -1, ToDoStatusId = -1 });
        export.Lines.Add($"{{\"table\":\"HatPriority\",\"row\":{{\"HatId\":\"{hat}\",\"PriorityId\":\"{waiting}\"}}}}");
        _ = export.Add("Hat", new { Title = "old ones", CompletedStatusId = 1 });

        var result = await Import(export.Content);
        Assert.Contains("1 task with the priority Waiting", result);
        Assert.Contains("become empty: Someday.", result);
        Assert.Contains("4 tasks with a cooldown", result);
        Assert.Contains("The hat \"only waiting\" is left out", result);
        Assert.Contains("The hat \"old ones\" is left out", result);
        Assert.Contains("0 hats", result);

        Assert.Equal("true|0", await GetTask(titles[0], "is_waiting_on::text, priority"));
        Assert.Equal("1", await GetTask(titles[2], "priority"));
        var repeats = new List<string?>();
        foreach (var title in titles[3..])
            repeats.Add(await GetTask(title, "repeat"));
        Assert.Equal(["2h", "18w", "1h", "99h", "99y"], repeats);
    }

    [Fact]
    public async Task What_was_deleted_goes_to_the_trash()
    {
        var export = new HatExport();
        var (name, title, inside) = (NewName("project"), NewName("task"), NewName("inside"));
        var projectId = export.Add("Project", new { Title = name, Deleted = true });
        _ = export.Add("TaskItem", new { Title = title, Deleted = true });
        _ = export.Add("TaskItem", new { Title = inside, ProjectId = projectId });

        Assert.Contains("2 were deleted", await Import(export.Content));
        var trash = await app.Client.GetPage("/trash");
        Assert.Contains(name, trash);
        Assert.Contains(title, trash);
        Assert.DoesNotContain(inside, await app.Client.GetPage("/tasks"));

        var id = await app.Database.Get<string>("select id from projects where name = $1", name);
        _ = await app.Client.Post("/trash/RestoreProject", new() { ["id"] = id! });
        Assert.Contains(inside, await app.Client.GetPage($"/projects/{id}"));
    }

    [Fact]
    public async Task A_newer_file_can_replace_the_first_one()
    {
        var export = new HatExport();
        var (name, title) = (NewName("project"), NewName("task"));
        var projectId = export.Add("Project", new { Title = name });
        var taskId = export.Add("TaskItem", new { Title = title, ProjectId = projectId });
        _ = await Import(export.Content);
        var id = await GetTask(title, "id");
        var newProjectId = await app.Database.Get<string>("select id from projects where name = $1", name);
        _ = await app.Client.Post("/projects/save", new() { ["id"] = newProjectId!, ["name"] = "Mine", ["status"] = "OnHold", ["isOngoing"] = "true" });
        var noteId = await app.AddNote(NewName());
        _ = await app.Client.Post("/projects/tasks/linknote", new() { ["id"] = id!, ["noteId"] = noteId });

        var newer = new HatExport();
        _ = newer.Add("Project", new { Id = projectId, Title = name + "!" });
        _ = newer.Add("TaskItem", new { Id = taskId.ToString().ToUpperInvariant(), Title = title + "!", IsRecurring = true, RecurringCooldownTimeframeId = 4, RecurringCooldownTimeAmount = 1, ProjectId = projectId });
        _ = newer.Add("RecurringTaskHistory", new { TaskItemId = taskId, CompletedOnUtc = "2026-01-01T00:00:00" });

        Assert.Contains("They stay as they are", await Import(newer.Content));
        Assert.Equal(id, await GetTask(title, "id"));

        Assert.Contains("were replaced", await Import(newer.Content, isReplacing: true));
        Assert.Equal($"{id}|1d|{{{noteId}}}|1", await GetTask(title + "!", "id, repeat, note_ids::text, (select count(*) from task_completions where task_id = project_tasks.id)"));
        // What Tasks in a Hat doesn't have
        Assert.Equal($"{name}!|1|true", await app.Database.Get<string>("select concat_ws('|', name, status, is_ongoing::text) from projects where id = $1", newProjectId!));
    }

    [Fact]
    public async Task The_order_of_the_daily_tasks()
    {
        var export = new HatExport();
        var titles = new[] { NewName("a"), NewName("b"), NewName("c") };
        foreach (var (title, order) in new[] { (titles[0], 7), (titles[1], 2), (titles[2], 7) })
            _ = export.Add("TaskItem", new { Title = title, IsDailyTask = true, DailyTaskSortOrder = order });
        _ = await Import(export.Content);
        async Task<string[]> GetOrder()
        {
            var page = await app.Client.GetPage("/tasks/daily");
            return titles.OrderBy(x => page.IndexOf(x)).ToArray();
        }

        Assert.Equal([titles[1], titles[0], titles[2]], await GetOrder());
        using (var response = await app.Client.Post("/projects/tasks/movedaily", new() { ["id"] = (await GetTask(titles[2], "id"))!, ["otherId"] = (await GetTask(titles[1], "id"))! }))
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([titles[2], titles[1], titles[0]], await GetOrder());

        // A new one comes last
        _ = await app.Client.Post("/projects/tasks/add", new() { ["titles"] = "Newest", ["isDaily"] = "true" });
        var last = await app.Client.GetPage("/tasks/daily");
        Assert.True(last.LastIndexOf("Newest") > last.LastIndexOf(titles[0]));
        using var other = await app.Client.Post("/projects/tasks/movedaily", new() { ["id"] = "nope", ["otherId"] = "nope" });
        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
    }
}
