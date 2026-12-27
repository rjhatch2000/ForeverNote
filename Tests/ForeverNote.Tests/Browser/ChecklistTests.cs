using ForeverNote.Tests.Infrastructure;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

public class ChecklistTests(App app, Infrastructure.Browser browser)
{
    private async Task<string> GetBody(string id) => (await app.GetNote<string>(id, "body"))!.Replace("<br>", "");

    [Fact]
    public async Task Make_a_checklist_and_check_an_item()
    {
        var id = await app.AddNote(NewName());
        await using var page = await browser.Open(app, $"/notes/note/{id}");
        await page.Editor.ClickAsync();
        await page.ClickToolbar("Checklist");
        await page.Page.Keyboard.TypeAsync("milk");
        await page.Page.Keyboard.PressAsync("Enter");
        await page.Page.Keyboard.TypeAsync("eggs");
        await page.WaitUntilSaved();
        Assert.Equal("<ul class=\"checklist\"><li>milk</li><li>eggs</li></ul>", await GetBody(id));

        // The box is at the left of the text
        var item = page.Editor.Locator("li").First;
        await item.ClickAsync(new() { Position = new() { X = 8, Y = 12 } });
        await Expect(item).ToHaveClassAsync("checked");
        await page.WaitUntilSaved();
        Assert.Equal("<ul class=\"checklist\"><li class=\"checked\">milk</li><li>eggs</li></ul>", await GetBody(id));

        await item.ClickAsync(new() { Position = new() { X = 40, Y = 12 } });
        await Expect(item).ToHaveClassAsync("checked");
    }

    [Fact]
    public async Task Give_an_item_a_due_date()
    {
        var id = await app.AddHtmlNote(NewName(), "<ul class=\"checklist\"><li>milk</li></ul>");
        await using var page = await browser.Open(app, $"/notes/note/{id}");
        await page.Editor.Locator("li").ClickAsync(new() { Position = new() { X = 40, Y = 12 } });
        await page.ClickToolbar("Due date");

        await page.Locate(".due-picker button", "Tomorrow").ClickAsync();

        await page.WaitUntilSaved();
        var tomorrow = await page.Page.EvaluateAsync<string>("(() => { const d = new Date(); d.setDate(d.getDate() + 1); return d.toLocaleDateString('sv') })()");
        Assert.Equal($"<ul class=\"checklist\"><li data-due=\"{tomorrow}\">milk</li></ul>", await GetBody(id));
    }

    [Theory]
    [InlineData("2026-12-27", "2026-12-27", "1d", "2026-12-28 1d")]
    [InlineData("2026-12-27", "2026-12-20", "1d", "2026-12-28 1d")]
    [InlineData("2027-01-31", "2027-01-31", "1m", "2027-02-28 1m-31")]
    [InlineData("2027-02-28", "2027-02-28", "1m-31", "2027-03-31 1m")]
    [InlineData("2028-02-29", "2028-02-29", "1y", "2029-02-28 1y-29")]
    [InlineData("2027-03-13", "2027-03-13", "1d", "2027-03-14 1d")]
    public async Task Next_date_of_a_repeating_item(string today, string dueOn, string repeat, string expected)
    {
        var id = await app.AddNote(NewName());
        // The clock changes there in the night of 2027-03-14
        await using var page = await browser.Open(app, $"/notes/note/{id}", timeZone: "America/New_York");

        var next = await page.Page.EvaluateAsync<string>("""
            ([today, dueOn, repeat]) => {
                const RealDate = Date;
                window.Date = class extends RealDate { constructor(...x) { x.length ? super(...x) : super(today + 'T12:00') } };
                const next = dueDates.getNext(dueOn, repeat);
                window.Date = RealDate;
                return next.due + ' ' + next.repeat;
            }
            """, new[] { today, dueOn, repeat });

        Assert.Equal(expected, next);
    }

    [Fact]
    public async Task Check_an_item_on_the_Tasks_page()
    {
        var text = NewName("milk");
        var id = await app.AddHtmlNote(NewName(), $"<ul class=\"checklist\"><li>{text}</li></ul>");
        await using var page = await browser.Open(app, "/tasks");

        // The box itself is hidden below its label
        await page.Locate(".task-item", text).Locator("input[type=checkbox]").First.CheckAsync(new() { Force = true });

        await Expect(page.Locate(".task-item", text).Locator("input[type=checkbox]").First).ToBeCheckedAsync();
        await WaitFor(async () => (await GetBody(id)).Contains("class=\"checked\""));
    }
}
