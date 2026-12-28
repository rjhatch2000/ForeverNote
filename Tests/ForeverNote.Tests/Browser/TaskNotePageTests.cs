using ForeverNote.Tests.Infrastructure;
using Microsoft.Playwright;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

public class TaskNotePageTests(App app, Infrastructure.Browser browser)
{
    private const string TASK_BUTTON = "Make a task of";

    private async Task<string> GetBody(string id) => (await app.GetNote<string>(id, "body"))!;

    private Task<bool> IsDone(string taskId) => app.Database.Get<bool>("select completed_on_utc is not null from project_tasks where id = $1", taskId);

    private static Task ClickItem(TestPage page, string text, float x = 40) =>
        page.Editor.Locator("li", new() { HasText = text }).Last.ClickAsync(new() { Position = new() { X = x, Y = 12 } });

    private static async Task Make(TestPage page)
    {
        await page.Locate("#note-task-form [type=submit]").ClickAsync();
        await Expect(page.Locate("#note-task-modal")).ToBeHiddenAsync();
    }

    // From the start of the first one to the end of the last one
    private static Task Select(TestPage page, string first, string last) => page.Page.EvaluateAsync("""
        ([first, last]) => {
            const find = text => { const w = document.createTreeWalker(document.querySelector('#note-form .note-editable'), NodeFilter.SHOW_TEXT); while (w.nextNode()) if (w.currentNode.data.includes(text)) return w.currentNode; };
            const a = find(first), b = find(last);
            getSelection().setBaseAndExtent(a, a.data.indexOf(first), b, b.data.indexOf(last) + last.length);
        }
        """, new[] { first, last });

    [Fact]
    public async Task A_checklist_line_becomes_a_task()
    {
        var id = await app.AddHtmlNote(NewName(), "<ul class=\"checklist\"><li data-due=\"2031-02-03\">milk<ul><li>low fat</li></ul></li><li>eggs</li></ul>");
        await using var page = await browser.Open(app, $"/notes/note/{id}");
        await ClickItem(page, "milk");
        await page.ClickToolbar(TASK_BUTTON);
        await Expect(page.Locate("#note-task-titles")).ToHaveValueAsync("milk");
        await Make(page);

        var row = page.Locate("#note-tasks .project-task", "milk");
        await Expect(row).ToBeVisibleAsync();
        await Expect(row.Locator(".task-due")).ToHaveTextAsync("Feb 3, 2031");
        var taskId = (await row.GetAttributeAsync("data-task-id"))!;
        await page.WaitUntilSaved();
        Assert.Contains($"<li data-task=\"{taskId}\">milk<ul><li>low fat</li></ul></li><li>eggs</li>", await GetBody(id));

        // The box in the text
        var item = page.Editor.Locator("li", new() { HasText = "milk" }).First;
        await item.ClickAsync(new() { Position = new() { X = 8, Y = 12 } });
        await Expect(item).ToHaveClassAsync("checked");
        await Expect(row.Locator("input")).ToBeCheckedAsync();
        Assert.True(await IsDone(taskId));

        // The box in the list below it, and then the text can still be changed
        await row.Locator("input").ClickAsync();
        await Expect(item).Not.ToHaveClassAsync("checked");
        await ClickItem(page, "eggs");
        await page.Page.Keyboard.PressAsync("End");
        await page.Page.Keyboard.TypeAsync("!");
        await page.WaitUntilSaved();
        Assert.Contains("eggs!", await GetBody(id));
        Assert.False(await IsDone(taskId));
        await Expect(page.Locate("#note-conflict")).ToBeHiddenAsync();

        // Right of the line
        var box = (await item.BoundingBoxAsync())!;
        await item.ClickAsync(new() { Position = new() { X = box.Width - 20, Y = 12 } });
        await page.Page.WaitForURLAsync($"**/projects/tasks/{taskId}");
        await page.Locate("#task-notes a").ClickAsync();
        await page.Page.WaitForURLAsync($"**/notes/note/{id}");
    }

    [Fact]
    public async Task Check_a_task_while_typing()
    {
        var (id, taskId) = await app.AddLinkedLine("milk");
        await using var page = await browser.Open(app, $"/notes/note/{id}");
        await ClickItem(page, "other");
        await page.Page.Keyboard.PressAsync("End");
        // Slow enough to type more before it is there
        await page.Page.RouteAsync("**/projects/tasks/setdone", async route => { await Task.Delay(1500); await route.ContinueAsync(); });
        await page.Page.Keyboard.TypeAsync(" one");
        await page.Editor.Locator("li").First.ClickAsync(new() { Position = new() { X = 8, Y = 12 } });
        await page.Page.Keyboard.TypeAsync(" two", new() { Delay = 100 });

        await Expect(page.Editor.Locator("li").First).ToHaveClassAsync("checked");
        await WaitFor(async () => (await GetBody(id)).Contains("other one two"));
        await page.WaitUntilSaved();
        await Expect(page.Locate("#note-conflict")).ToBeHiddenAsync();
        Assert.True(await IsDone(taskId));
        Assert.Contains("checked", await GetBody(id));
    }

    [Fact]
    public async Task Several_lines_become_tasks()
    {
        var id = await app.AddHtmlNote(NewName(), "<ul class=\"checklist\"><li>one</li><li class=\"checked\">done</li><li>two</li></ul><p>end</p>");
        await using var page = await browser.Open(app, $"/notes/note/{id}");
        await Select(page, "one", "two");
        await page.ClickToolbar(TASK_BUTTON);
        var titles = page.Locate("#note-task-titles");
        await Expect(titles).ToHaveValueAsync("one\ntwo");

        // Otherwise it isn't clear which line is which task
        await titles.FillAsync("one");
        await page.Locate("#note-task-form [type=submit]").ClickAsync();
        await Expect(page.Locate("#note-task-error")).ToContainTextAsync("2");
        await titles.FillAsync("first\nsecond");
        await Make(page);

        await page.WaitUntilSaved();
        var ids = (await page.Locate("#note-tasks .note-task-list").GetAttributeAsync("data-new-task-ids"))!.Split(' ');
        Assert.Contains($"<li data-task=\"{ids[0]}\">one</li><li class=\"checked\">done</li><li data-task=\"{ids[1]}\">two</li>", await GetBody(id));
        Assert.Equal("second", await app.Database.Get<string>("select title from project_tasks where id = $1", ids[1]));
    }

    [Fact]
    public async Task Selected_text_becomes_a_task_and_stays_as_it_is()
    {
        const string BODY = "<p>Let us ask Sam about the paint.</p>";
        var notebookId = await app.AddNotebook(NewName());
        var project = NewName();
        var projectId = await app.AddProject(project, new() { ["notebookId"] = notebookId });
        var id = await app.AddHtmlNote(NewName(), BODY, notebookId);
        await using var page = await browser.Open(app, $"/notes/note/{id}");
        await Select(page, "ask Sam", "the paint");
        await page.ClickToolbar(TASK_BUTTON);

        await Expect(page.Locate("#note-task-titles")).ToHaveValueAsync("ask Sam about the paint");
        await Expect(page.Locate("#note-task-is-line")).ToBeHiddenAsync();
        // The notebook of the note is the background of this project
        await Expect(page.Locate("#note-task-project")).ToHaveValueAsync(projectId);
        await Make(page);

        await Expect(page.Locate("#note-tasks .project-task", "ask Sam about the paint")).ToContainTextAsync(project);
        Assert.Equal(BODY, await GetBody(id));
    }

    [Fact]
    public async Task A_whole_note_becomes_a_task()
    {
        var title = NewName();
        var id = await app.AddNote(title);
        await using var page = await browser.Open(app, $"/notes/note/{id}", new Screen(390, 844, true));
        await page.Press(page.Locate("#note-tasks .task-make"));
        await Expect(page.Locate("#note-task-titles")).ToHaveValueAsync(title);
        await page.AssertInScreen(page.Locate("#note-task-form [type=submit]"));
        await page.Press(page.Locate("#note-task-form [type=submit]"));
        await Expect(page.Locate("#note-tasks .project-task", title)).ToBeVisibleAsync();
        await page.AssertFits();
    }

    [Fact]
    public async Task Enter_and_paste_with_a_linked_line()
    {
        var (id, taskId) = await app.AddLinkedLine("milk");
        await using var page = await browser.Open(app, $"/notes/note/{id}");
        await ClickItem(page, "milk");
        await page.Page.Keyboard.PressAsync("End");
        await page.Page.Keyboard.PressAsync("Enter");
        await page.Page.Keyboard.TypeAsync("new");
        await page.WaitUntilSaved();
        Assert.Contains($"<li data-task=\"{taskId}\">milk</li><li>new</li>", await GetBody(id));

        // A line that is moved stays linked, but one of another task isn't
        await ClickItem(page, "other");
        await page.Page.EvaluateAsync("""
            id => {
                const data = new DataTransfer();
                data.setData('text/html', `<ul class="checklist"><li data-task="${id}">moved</li><li data-task="0123456789abcdef01234567">strange</li></ul>`);
                document.querySelector('#note-form .note-editable').dispatchEvent(new ClipboardEvent('paste', { clipboardData: data, bubbles: true, cancelable: true }));
            }
            """, taskId);
        await page.WaitUntilSaved();
        var body = await GetBody(id);
        Assert.Contains($"<li data-task=\"{taskId}\">moved", body);
        Assert.Contains("strange", body);
        Assert.DoesNotContain("0123456789abcdef01234567", body);
    }

    [Fact]
    public async Task The_pop_up_closes_when_the_task_is_made_before_it_is_fully_open()
    {
        var id = await app.AddNote(NewName());
        await using var page = await browser.Open(app, $"/notes/note/{id}");
        // The answer of the server is there at once
        _ = await page.Page.EvaluateAsync("""
            const list = document.querySelector('.note-task-list').outerHTML;
            window.postForm = async () => ({ ok: true, text: async () => list });
            noteTasks.open('quick');
            document.getElementById('note-task-form').requestSubmit();
            """);
        await Expect(page.Locate("#note-task-form [type=submit]")).ToBeEnabledAsync();
        await page.Page.WaitForTimeoutAsync(1000);
        await Expect(page.Locate("#note-task-modal")).ToBeHiddenAsync();
    }

    [Fact]
    public async Task A_repeating_item_becomes_a_repeating_task()
    {
        var id = await app.AddHtmlNote(NewName(), "<ul class=\"checklist\"><li data-due=\"2031-02-03\" data-repeat=\"1w\">water</li></ul>");
        await using var page = await browser.Open(app, $"/notes/note/{id}");
        await ClickItem(page, "water");
        await page.ClickToolbar(TASK_BUTTON);

        await Make(page);

        var row = page.Locate("#note-tasks .project-task", "water");
        await Expect(row).ToContainTextAsync("1 week");
        await page.WaitUntilSaved();
        Assert.DoesNotContain("data-repeat", await GetBody(id));

        // It is done for now, and has its next date
        await page.Editor.Locator("li").First.ClickAsync(new() { Position = new() { X = 8, Y = 12 } });
        await Expect(row.Locator("input")).ToBeCheckedAsync();
        Assert.Equal("2031-02-10", await app.Database.Get<string>("select due_on::text from project_tasks where id = $1", (await row.GetAttributeAsync("data-task-id"))!));

        // It has to be done again while the note is open, and that is no reason to ask which version to keep
        await app.Database.Execute("update project_tasks set ready_on_utc = now() where id = $1", (await row.GetAttributeAsync("data-task-id"))!);
        await ClickItem(page, "water");
        await page.Page.Keyboard.PressAsync("End");
        await page.Page.Keyboard.TypeAsync("ing");
        await WaitFor(async () => (await GetBody(id)).Contains("watering"));
        await page.WaitUntilSaved();
        await Expect(page.Locate("#note-conflict")).ToBeHiddenAsync();
        Assert.DoesNotContain("checked", await GetBody(id));
    }

    [Fact]
    public async Task Link_a_note_and_keep_the_rest_of_the_form()
    {
        var title = NewName("Background");
        var noteId = await app.AddNote(title);
        var id = await app.AddTask(NewName());
        await using var page = await browser.Open(app, $"/projects/tasks/{id}");
        await page.Locate("#task-description").FillAsync("not saved yet");
        await page.Locate(".note-link").ClickAsync();
        await page.Locate("#link-note-modal [type=search]").FillAsync(title);
        await Expect(page.Locate(".found-note")).ToHaveCountAsync(1);
        await page.Locate(".found-note", title).ClickAsync();

        await Expect(page.Locate("#task-notes a", title)).ToBeVisibleAsync();
        await Expect(page.Locate("#link-note-modal")).ToBeHiddenAsync();
        await Expect(page.Locate("#task-description")).ToHaveValueAsync("not saved yet");
        Assert.Contains(noteId, await app.Database.Get<string>("select note_ids::text from project_tasks where id = $1", id));

        await page.Locate(".note-unlink").ClickAsync();
        await Expect(page.Locate("#task-notes a")).ToHaveCountAsync(0);
    }
}
