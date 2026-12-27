using ForeverNote.Tests.Infrastructure;
using System.Net;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

public class TasksTests(App app)
{
    [Fact]
    public async Task Open_items_are_on_the_page_until_they_are_done()
    {
        var item = NewName("milk");
        var done = NewName("eggs");
        var id = await app.AddHtmlNote(NewName(), $"<ul class=\"checklist\"><li>{item}</li><li class=\"checked\">{done}</li></ul>");

        var page = await app.Client.GetPage("/tasks");
        Assert.Contains(item, page);
        Assert.DoesNotContain(done, page);

        using var response = await app.Client.Post("/tasks/setdone", new() { ["noteId"] = id, ["index"] = "0", ["text"] = item, ["isDone"] = "true" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains($"<li class=\"checked\">{item}</li>", await app.GetNote<string>(id, "body"));
        Assert.DoesNotContain(item, await app.Client.GetPage("/tasks"));
    }

    [Fact]
    public async Task Due_date_and_repeat()
    {
        var id = await app.AddHtmlNote(NewName(), "<ul class=\"checklist\"><li>water</li></ul>");
        async Task<HttpStatusCode> Set(string noteId, string text, string dueOn, string repeat)
        {
            using var response = await app.Client.Post("/tasks/setdue",
                new() { ["noteId"] = noteId, ["index"] = "0", ["text"] = text, ["dueOn"] = dueOn, ["repeat"] = repeat });
            return response.StatusCode;
        }

        Assert.Equal(HttpStatusCode.OK, await Set(id, "water", "2031-02-03", "1w"));
        Assert.Equal("<ul class=\"checklist\"><li data-due=\"2031-02-03\" data-repeat=\"1w\">water</li></ul>", await app.GetNote<string>(id, "body"));

        Assert.Equal(HttpStatusCode.BadRequest, await Set(id, "water", "2031-02-30", ""));
        Assert.Equal(HttpStatusCode.BadRequest, await Set(id, "water", "2031-02-03", "often"));
        Assert.Equal(HttpStatusCode.Conflict, await Set(id, "gone", "2031-02-03", ""));
        Assert.Equal(HttpStatusCode.NotFound, await Set("nope", "water", "2031-02-03", ""));

        Assert.Equal(HttpStatusCode.OK, await Set(id, "water", "", ""));
        Assert.Equal("<ul class=\"checklist\"><li>water</li></ul>", await app.GetNote<string>(id, "body"));
    }

    [Fact]
    public async Task Items_checked_at_the_same_time_are_all_done()
    {
        var id = await app.AddHtmlNote(NewName(), "<ul class=\"checklist\">" + string.Concat(Enumerable.Range(0, 8).Select(x => $"<li>i{x}</li>")) + "</ul>");
        _ = await app.Client.Get("/tags");

        _ = await Task.WhenAll(Enumerable.Range(0, 8).Select(x =>
            app.Client.Post("/tasks/setdone", new() { ["noteId"] = id, ["index"] = $"{x}", ["text"] = $"i{x}", ["isDone"] = "true" })));

        Assert.Equal(9, (await app.GetNote<string>(id, "body"))!.Split("\"checked\"").Length);
    }
}
