using ForeverNote.Tests.Infrastructure;
using System.Net;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// Bingo. Has its own app, because there is one card.
/// </summary>
public class BingoTests(OwnApp app) : IClassFixture<OwnApp>
{
    private Task<string> GetPage() => app.Client.GetPage("/hat/bingo");

    private async Task Post(string action, Dictionary<string, string>? values = null)
    {
        using var response = await app.Client.Post($"/hat/bingo/{action}", values ?? []);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private async Task<string[]> GetCard() => (await app.Database.Get<string>("select array_to_string(task_ids, ',') from bingo_cards"))!.Split(',');

    private Task SetDone(string id, bool isDone = true) => app.SetTask(id, "setdone", "isDone", isDone ? "true" : "false");

    private async Task<string> AddReward(string title)
    {
        _ = await app.Client.Post("/projects/tasks/add", new() { ["titles"] = title, ["isReward"] = "true" });
        return (await app.Database.Get<string>("select id from project_tasks where title = $1", title))!;
    }

    // In one test, because there is one card
    [Fact]
    public async Task Play()
    {
        _ = await GetPage();
        var hatId = (await app.Database.Get<string>("select id from hats"))!;
        var reward = await AddReward("A walk");
        for (var i = 0; i < 7; i++)
            _ = await app.AddTask($"Task {i}");
        Dictionary<string, string> card = new() { ["hatId"] = hatId, ["size"] = "3", ["rewardId"] = reward };

        // The reward itself doesn't fill it
        await Post("new", card);
        Assert.Contains("have enough tasks: this card needs 8", WebUtility.HtmlDecode(await GetPage()));
        Assert.Equal(0L, await app.Database.Get<long>("select count(*) from bingo_cards"));
        for (var i = 7; i < 10; i++)
            _ = await app.AddTask($"Task {i}");
        await Post("new", new(card) { ["size"] = "7" });
        Assert.Equal(0L, await app.Database.Get<long>("select count(*) from bingo_cards"));
        await Post("new", card);
        var ids = await GetCard();
        Assert.Equal(9, ids.Distinct().Count());
        Assert.Equal("", ids[4]);
        Assert.DoesNotContain(reward, ids);
        Assert.DoesNotContain("bingo-error", await GetPage());

        // Only what isn't done is drawn, and another one every time
        await SetDone(ids[0]);
        var last = "";
        for (var i = 0; i < 10; i++)
        {
            await Post("draw");
            var drawn = (await app.Database.Get<string>("select task_id from bingo_cards"))!;
            Assert.Contains(drawn, ids);
            Assert.NotEqual(ids[0], drawn);
            Assert.NotEqual(last, drawn);
            last = drawn;
        }

        // No reward before there is a bingo
        await Post("take");
        Assert.False(await app.Database.Get<bool>("select completed_on_utc is not null from project_tasks where id = $1", reward));
        // Over the free square, and wherever it was checked
        await Post("done", new() { ["taskId"] = ids[8] });
        Assert.Contains("bingo-won", await GetPage());
        await Post("undo", new() { ["taskId"] = ids[8] });
        Assert.DoesNotContain("bingo-won", await GetPage());

        // A repeating task that is open again still counts
        _ = await app.Client.Post("/projects/tasks/save", new() { ["id"] = ids[8], ["repeatCount"] = "1", ["repeatUnit"] = "d" });
        await SetDone(ids[8]);
        await app.Database.Execute("update project_tasks set ready_on_utc = now() where id = $1", ids[8]);
        _ = await app.Client.GetPage("/tasks");
        Assert.True(await app.Database.Get<bool>("select completed_on_utc is null from project_tasks where id = $1", ids[8]));
        Assert.Contains("bingo-won", await GetPage());

        // It was won, so it doesn't cost one that was earned
        _ = await app.Client.Post("/tasks/rewards/save", new() { ["every"] = "5" });
        await Post("take");
        await Post("take");
        Assert.True(await app.Database.Get<bool>("select completed_on_utc is not null from project_tasks where id = $1", reward));
        Assert.Contains("bingo-taken", await GetPage());
        Assert.Contains("No reward yet", await app.Client.GetPage("/tasks/rewards/status"));

        // A deleted task gets a replacement, or becomes free
        await Post("new", card);
        ids = await GetCard();
        _ = await app.Client.Post("/projects/tasks/delete", new() { ["id"] = ids[0] });
        Assert.Contains("bingo-refill", await GetPage());
        await Post("refill");
        var filled = await GetCard();
        Assert.NotEqual(ids[0], filled[0]);
        Assert.Equal(ids[1..], filled[1..]);
        Assert.DoesNotContain("bingo-refill", await GetPage());

        // A surprise, but there is no reward left
        await app.Database.Execute("update bingo_cards set task_ids = array['','','']::text[] || task_ids[4:9]");
        await Post("reward");
        Assert.Contains("There is no reward to take now", await GetPage());
        var surprise = await AddReward("A film");
        await Post("reward");
        Assert.Equal(surprise, await app.Database.Get<string>("select reward_id from bingo_cards"));
        Assert.Contains("A film", await app.Client.GetPage("/print/bingo"));
    }
}
