using ForeverNote.Core.Data.Postgres;
using ForeverNote.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using System.Net;

namespace ForeverNote.Tests.Web;

/// <summary>
/// An app that finds the tables of its very first version, with notes in them
/// </summary>
public sealed class AppWithOldDatabase : App
{
    public const string PLAIN = "a00000000000000000000001";
    public const string HTML = "a00000000000000000000002";
    public const string TRASHED = "a00000000000000000000003";
    public const string INBOX = "b00000000000000000000001";
    public const string WORK = "b00000000000000000000002";

    /// <summary>Everything in the notes and notebooks that was there before the upgrade, by table</summary>
    public Dictionary<string, (string Columns, string Content)> Before { get; } = [];

    protected override async Task PrepareDatabase()
    {
        await using (var context = new ForeverNoteDbContext(
            new DbContextOptionsBuilder<ForeverNoteDbContext>().UseNpgsql(Database.ConnectionString).Options))
        {
            var migrator = context.GetService<IMigrator>();
            await migrator.MigrateAsync(context.Database.GetMigrations().First());
        }

        await Insert("notebooks", new() { ["id"] = INBOX, ["name"] = "inbox " });
        await Insert("notebooks", new() { ["id"] = WORK, ["name"] = "Work", ["parent_notebook_id"] = "" });
        await Insert("notes", new() { ["id"] = PLAIN, ["title"] = "Plain", ["body"] = "1 < 2 and 3 > 2", ["notebook_id"] = WORK });
        await Insert("notes", new() { ["id"] = HTML, ["title"] = "Html", ["body"] = "<p>green&nbsp;tea &amp; <b>milk</b></p>", ["notebook_id"] = WORK });
        await Insert("notes", new() { ["id"] = TRASHED, ["title"] = "Trashed", ["body"] = "gone", ["notebook_id"] = INBOX, ["is_deleted"] = true });

        // Empty ones that nothing uses, that a note uses, and one with something in it
        await Insert("pictures", new() { ["id"] = "c00000000000000000000001", ["picture_binary"] = Array.Empty<byte>() });
        await Insert("pictures", new() { ["id"] = "c00000000000000000000002", ["picture_binary"] = Array.Empty<byte>() });
        await Database.Execute("update notes set note_pictures = '[{\"PictureId\": \"c00000000000000000000002\"}]' where id = $1", TRASHED);
        await Insert("pictures", new() { ["id"] = "c00000000000000000000003", ["picture_binary"] = new byte[] { 1 } });
        await Insert("pictures", new() { ["id"] = "c00000000000000000000004" });

        foreach (var table in new[] { "notebooks", "notes" })
        {
            var columns = await Database.Get<string>(
                // The order of the notebooks is another one since
                "select string_agg(column_name, ', ' order by ordinal_position) from information_schema.columns where table_name = $1 and column_name <> 'display_order'", table);
            Before[table] = (columns!, await GetContent(table, columns!));
        }
    }

    // Everything that can't be empty and isn't given gets the value that a new row would have
    private Task Insert(string table, Dictionary<string, object> values) => Insert(Database, table, values);

    public static async Task Insert(TestDatabase database, string table, Dictionary<string, object> values)
    {
        var others = await database.Get<string>("""
            select string_agg(column_name || '=' || case
                when data_type = 'boolean' then 'false'
                when data_type like 'timestamp%' then '2026-01-02T03:04:05Z'
                when data_type = 'ARRAY' then '{}'
                when data_type = 'jsonb' then '[]'
                when data_type = 'uuid' then '00000000-0000-0000-0000-000000000000'
                when data_type = 'text' then ''
                else '0' end, '|')
            from information_schema.columns where table_name = $1 and is_nullable = 'NO'
            """, table);
        var columns = others!.Split('|').Select(x => x.Split('=')).ToDictionary(x => x[0], x => $"'{x[1]}'");
        var parameters = new List<object>();
        foreach (var (name, value) in values)
        {
            parameters.Add(value);
            columns[name] = $"${parameters.Count}";
        }
        await database.Execute($"insert into {table} ({string.Join(", ", columns.Keys)}) values ({string.Join(", ", columns.Values)})", [.. parameters]);
    }

    public async Task<string> GetContent(string table, string columns)
    {
        return (await Database.Get<string>($"select string_agg(x::text, e'\\n' order by x.id) from (select {columns} from {table}) x"))!;
    }
}

public class UpgradeTests(AppWithOldDatabase app) : IClassFixture<AppWithOldDatabase>
{
    [Fact]
    public async Task Who_was_administrator_or_could_invite_still_can()
    {
        await using var database = await TestDatabase.Create();
        await using var context = new ForeverNoteDbContext(new DbContextOptionsBuilder<ForeverNoteDbContext>().UseNpgsql(database.ConnectionString).Options);
        var migrator = context.GetService<IMigrator>();
        var migrations = context.Database.GetMigrations().ToList();
        var before = migrations[migrations.FindIndex(x => x.EndsWith("_Roles", StringComparison.Ordinal)) - 1];
        await migrator.MigrateAsync(before, TestContext.Current.CancellationToken);
        foreach (var (id, isAdmin, canInvite) in new[] { ("a", true, false), ("b", false, true), ("c", false, false), ("d", true, true) })
            await AppWithOldDatabase.Insert(database, "users", new() { ["id"] = id, ["is_admin"] = isAdmin, ["can_invite"] = canInvite });
        await AppWithOldDatabase.Insert(database, "settings", new() { ["id"] = "s", ["name"] = "registrationsettings", ["metadata"] = "{\"Mode\":1,\"EveryoneCanInvite\":true,\"Address\":null}" });

        await migrator.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("a{administrator} b{inviter} c{} d{administrator,inviter}", await database.Get<string>("select string_agg(id || role_ids::text, ' ' order by id) from users"));
        Assert.Equal("{InviteOthers}", await database.Get<string>("select permission_names::text from roles where id = 'user'"));

        // And back
        await migrator.MigrateAsync(before, TestContext.Current.CancellationToken);
        Assert.Equal("a10 b01 c00 d11", await database.Get<string>("select string_agg(id || is_admin::int || can_invite::int, ' ' order by id) from users"));
    }

    // One test, because opening a note changes when it was opened last
    [Fact]
    public async Task Everything_is_still_there_after_the_upgrade()
    {
        foreach (var (table, (columns, content)) in app.Before)
            Assert.Equal(content, await app.GetContent(table, columns));

        Assert.False(await app.GetNote<bool>(AppWithOldDatabase.PLAIN, "body_is_html"));
        Assert.True(await app.GetNote<bool>(AppWithOldDatabase.HTML, "body_is_html"));
        Assert.True(await app.GetNotebook<bool>(AppWithOldDatabase.INBOX, "is_inbox"));
        Assert.False(await app.GetNotebook<bool>(AppWithOldDatabase.WORK, "is_inbox"));
        Assert.Equal(-999, await app.GetNotebook<int>(AppWithOldDatabase.INBOX, "display_order"));
        Assert.Equal(999, await app.GetNotebook<int>(AppWithOldDatabase.WORK, "display_order"));

        // The days in the trash start with the upgrade
        Assert.True(await app.GetNote<bool>(AppWithOldDatabase.TRASHED, "deleted_on_utc > now() - interval '1 hour'"));
        Assert.True(await app.GetNote<bool>(AppWithOldDatabase.PLAIN, "deleted_on_utc is null"));

        // It all belongs to the account that is there, which is the administrator
        foreach (var table in new[] { "notebooks", "notes", "pictures" })
            Assert.Equal(1L, await app.Database.Get<long>($"select count(distinct user_id) from {table} where user_id = (select id from users where 'administrator' = any(role_ids))"));
        Assert.Equal(0L, await app.Database.Get<long>("select count(*) from (select user_id from notebooks union all select user_id from notes union all select user_id from pictures) x where user_id = ''"));

        Assert.Equal("2, 3, 4", await app.Database.Get<string>("select string_agg(right(id, 1), ', ' order by id) from pictures"));

        Assert.Contains("1 &lt; 2 and 3 &gt; 2", WebUtility.HtmlDecode(await app.Client.GetPage($"/notes/note/{AppWithOldDatabase.PLAIN}")));
        Assert.Contains("Trashed", await app.Client.GetPage("/trash"));
        Assert.Contains(AppWithOldDatabase.HTML, await app.Client.GetPage("/search?q=%22green+tea%22"));
        Assert.Equal(AppWithOldDatabase.INBOX, await app.GetNote<string>(await app.AddNote("New"), "notebook_id"));
    }
}
