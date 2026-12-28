using ForeverNote.Tests.Infrastructure;
using System.Text.Json;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

/// <summary>
/// Earning rewards. Has its own app, because every task that is done counts.
/// </summary>
public class RewardTests(OwnApp app) : IClassFixture<OwnApp>
{
    private Task Post(string action, int every = 0) => app.Client.Post($"/tasks/rewards/{action}", new() { ["every"] = $"{every}" });

    private async Task<string> GetStatus()
    {
        var text = Regex.Replace(await app.Client.GetPage("/tasks/rewards/status"), "<[^>]*>", " ");
        return Regex.Replace(text, "\\s+", " ").Trim().Replace(" done for the next one", "");
    }

    private async Task<bool> SetDone(string id, bool isDone = true)
    {
        using var response = await app.Client.Post("/projects/tasks/setdone", new() { ["id"] = id, ["isDone"] = isDone ? "true" : "false" });
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("hasEarnedReward").GetBoolean();
    }

    private async Task<string> AddReward(string title)
    {
        _ = await app.Client.Post("/projects/tasks/add", new() { ["titles"] = title, ["isReward"] = "true" });
        return (await app.Database.Get<string>("select id from project_tasks where title = $1 and is_reward", title))!;
    }

    // In one test, because there is one count
    [Fact]
    public async Task Earn_and_take()
    {
        Assert.False(await SetDone(await app.AddTask(NewName())));
        Assert.Equal("", await GetStatus());
        Assert.Contains("reward-intro", await app.Client.GetPage("/tasks/rewards"));
        await Post("save", 0);
        await Post("save", 101);
        Assert.Equal("", await GetStatus());

        // What was done before doesn't count
        await Post("save", 2);
        Assert.Equal("No reward yet 0 of 2 tasks", await GetStatus());
        var (first, second) = (await app.AddTask(NewName()), await app.AddTask(NewName()));
        Assert.False(await SetDone(first));
        Assert.DoesNotContain("reward-hint", await app.Client.GetPage("/"));
        Assert.True(await SetDone(second));
        Assert.Equal("You can take a reward 0 of 2 tasks", await GetStatus());
        Assert.Contains("You earned a reward.", await app.Client.GetPage("/"));
        // It wasn't done after all
        Assert.False(await SetDone(second, false));
        Assert.Equal("No reward yet 1 of 2 tasks", await GetStatus());
        _ = await SetDone(second);
        // Cleaning up doesn't take it away
        _ = await app.Client.Post("/projects/tasks/delete", new() { ["id"] = second });
        Assert.Equal("You can take a reward 0 of 2 tasks", await GetStatus());

        // Every time of a repeating task
        var daily = await app.AddTask(NewName());
        _ = await app.Client.Post("/projects/tasks/save", new() { ["id"] = daily, ["repeatCount"] = "1", ["repeatUnit"] = "d" });
        _ = await SetDone(daily);
        await app.Database.Execute("update project_tasks set ready_on_utc = now() where id = $1", daily);
        _ = await app.Client.GetPage("/tasks");
        Assert.Equal("You can take a reward 1 of 2 tasks", await GetStatus());
        Assert.True(await SetDone(daily));
        Assert.Equal("You can take 2 rewards 0 of 2 tasks", await GetStatus());

        // Taking them, also one of a project of rewards
        var title = NewName("treat");
        var treat = await AddReward(title);
        var projectId = await app.AddProject(NewName(), new() { ["isReward"] = "true" });
        var other = await app.AddTask(NewName(), projectId);
        var page = await app.Client.GetPage("/tasks/rewards");
        Assert.Contains(title, page);
        Assert.Contains(other, page);
        Assert.False(await SetDone(treat));
        Assert.Equal("You can take a reward 0 of 2 tasks", await GetStatus());
        _ = await SetDone(other);
        Assert.Equal("No reward yet 0 of 2 tasks", await GetStatus());
        _ = await SetDone(await AddReward(NewName("treat")));
        Assert.Equal("You took a reward too many 0 of 2 tasks", await GetStatus());

        // Another number keeps what there is
        _ = await SetDone(await app.AddTask(NewName()));
        await Post("save", 4);
        Assert.Equal("You took a reward too many 1 of 4 tasks", await GetStatus());
        _ = await SetDone(await app.AddTask(NewName()));
        _ = await SetDone(await app.AddTask(NewName()));
        await Post("save", 2);
        Assert.Equal("You took a reward too many 1 of 2 tasks", await GetStatus());
        // This one pays it back
        Assert.False(await SetDone(await app.AddTask(NewName())));
        Assert.Equal("No reward yet 0 of 2 tasks", await GetStatus());

        await Post("stop");
        Assert.Equal("", await GetStatus());
    }
}
