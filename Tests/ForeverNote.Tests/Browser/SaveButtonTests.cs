using ForeverNote.Tests.Infrastructure;
using Microsoft.Playwright;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

/// <summary>
/// A button to save is only on when there is something to save
/// </summary>
public class SaveButtonTests(OwnApp app, Infrastructure.Browser browser) : IClassFixture<OwnApp>
{
    private static async Task AssertFollows(ILocator field, ILocator button, string other)
    {
        await Expect(button).ToBeDisabledAsync();
        var value = await field.InputValueAsync();
        await field.FillAsync(other);
        await Expect(button).ToBeEnabledAsync();
        await field.FillAsync(value);
        await Expect(button).ToBeDisabledAsync();
    }

    [Fact]
    public async Task Off_until_something_changes()
    {
        var projectId = await app.AddProject(NewName());
        var taskId = await app.AddTask(NewName(), projectId);
        // With lines and characters that browsers and the server write in different ways
        await app.Database.Execute("update project_tasks set description = E'a\r\nb & \"c\"\n' where id = $1", taskId);
        await app.Database.Execute("update message_templates set is_html = true, body = '<p>a &amp; b<br/>c</p><p><a href=\"{Link}\">x</a></p>' where kind = 6");
        await using var page = await browser.Open(app, "/");
        foreach (var (path, form, field, other) in new[]
        {
            ("/settings", "#settings-form", "[name=AppName]", "Other"),
            ("/settings", "#email form", "[name=Port]", "99"),
            ("/settings", "#storage form", "[name=folder]", "X:\\other"),
            ("/settings/accounts", "#inactivity-form", "[name=InactiveMonths]", "4"),
            ("/settings/roles/user", "#role-form", "[name=maxNotes]", "5"),
            ("/settings/email-texts/Alert", "#email-text-form", "[name=body]", "{Message}!"),
            ("/settings/email-texts/Approved", "#email-text-form", "[name=subject]", "Other"),
            ($"/projects/{projectId}/edit", "#project-form", "[name=name]", "Other"),
            ($"/projects/tasks/{taskId}", "#task-form", "[name=description]", "Other"),
            ("/hat/new", "#hat-form", "[name=name]", "Other"),
            ("/", "#quick-note", "[name=Title]", "Other"),
        })
        {
            var response = await page.Page.GotoAsync(path);
            Assert.True(response!.Ok, $"{path} gave {response.Status}");
            await AssertFollows(page.Locate($"{form} {field}"), page.Locate($"{form} .btn-save"), other);
        }

        // Boxes and lists too
        _ = await page.Page.GotoAsync($"/projects/tasks/{taskId}");
        var save = page.Locate("#task-form .btn-save");
        await page.Locate("#task-todo").CheckAsync();
        await Expect(save).ToBeEnabledAsync();
        await page.Locate("#task-todo").UncheckAsync();
        await Expect(save).ToBeDisabledAsync();
        _ = await page.Locate("#task-priority").SelectOptionAsync(new SelectOptionValue { Index = 2 });
        await Expect(save).ToBeEnabledAsync();
        await save.ClickAsync();
        await WaitFor(async () => await app.Database.Get<int>("select priority from project_tasks where id = $1", taskId) != 0);
    }

    [Fact]
    public async Task On_for_what_was_refused()
    {
        await using var page = await browser.Open(app, "/settings/email-texts/Invitation");
        await page.Locate("#email-body").FillAsync("nothing");
        await page.Locate("#email-text-form .btn-save").ClickAsync();
        await Expect(page.Locate("#email-text-error")).ToBeVisibleAsync();
        await Expect(page.Locate("#email-text-form .btn-save")).ToBeEnabledAsync();
    }

    [Fact]
    public async Task In_the_editor_of_an_email()
    {
        await app.Database.Execute("update message_templates set is_html = true, body = '<p><a href=\"{Link}\">x</a> end</p>' where kind = 8");
        await using var page = await browser.Open(app, "/settings/email-texts/ExistingAccount");
        var save = page.Locate("#email-text-form .btn-save");
        await Expect(save).ToBeDisabledAsync();
        await page.Locate("[data-placeholder='{Email}']").ClickAsync();
        await Expect(save).ToBeEnabledAsync();
        _ = await page.Page.ReloadAsync();
        await page.Locate("#email-text-form .note-editable").ClickAsync();
        await Expect(save).ToBeDisabledAsync();
        await page.Page.Keyboard.TypeAsync("more");
        await Expect(save).ToBeEnabledAsync();
    }

    [Fact]
    public async Task In_windows()
    {
        var notebookId = await app.AddNotebook(NewName());
        await using var page = await browser.Open(app, "/notebooks");
        var actions = page.Locate($"#notebook-list .notebook-actions[data-notebook-id='{notebookId}'], .notebook-actions[data-notebook-id='{notebookId}']").First;
        foreach (var (action, modal, field) in new[] { ("edit", "#edit-notebook-modal", "[name=Description]"), ("add-note", "#create-note-modal", "[name=Title]") })
        {
            await actions.Locator("> .btn").ClickAsync();
            await actions.Locator($"[data-notebook-action={action}]").ClickAsync();
            await AssertFollows(page.Locate($"{modal} {field}"), page.Locate($"{modal} .btn-save"), "Other");
            await page.Locate($"{modal} .btn-close").ClickAsync();
            await Expect(page.Locate(".modal-backdrop")).ToHaveCountAsync(0);
        }

        // The suggested time of a new alert can be saved, and after that only a change
        _ = await page.Page.GotoAsync($"/notes/note/{await app.AddNote(NewName())}");
        await page.Locate(".alert-add").ClickAsync();
        await page.Locate("#alert-form .btn-save").ClickAsync();
        await page.Locate(".alert-edit").ClickAsync();
        await AssertFollows(page.Locate("#alert-message"), page.Locate("#alert-form .btn-save"), "Other");
    }

    [Fact]
    public async Task On_the_page_of_a_note()
    {
        var id = await app.AddHtmlNote(NewName(), "<p>start</p>");
        await using var page = await browser.Open(app, $"/notes/note/{id}");
        var save = page.Locate("#note-form .btn-save");
        await Expect(save).ToBeDisabledAsync();
        var gray = await save.EvaluateAsync<string>("x => getComputedStyle(x).backgroundColor");
        Assert.Equal(await page.Page.EvaluateAsync<string>("() => { const x = document.createElement('div'); x.style.background = 'var(--bs-secondary-bg)'; document.body.append(x); return getComputedStyle(x).backgroundColor; }"), gray);
        await page.Locate("[name='Note.Title']").FillAsync("Other");
        await Expect(save).ToBeEnabledAsync();
        await Expect(save).Not.ToHaveCSSAsync("background-color", gray);
        await save.ClickAsync();
        await page.WaitUntilSaved();
        await Expect(save).ToBeDisabledAsync();
        Assert.Equal("Other", await app.GetNote<string>(id, "title"));
    }

    [Fact]
    public async Task Asks_before_changes_are_lost()
    {
        var taskId = await app.AddTask(NewName());
        await using var first = await browser.Open(app, "/tags");
        // The other one says OK to everything
        var page = await first.Page.Context.NewPageAsync();
        _ = await page.GotoAsync($"/projects/tasks/{taskId}");
        var asked = new List<string>();
        var isLeaving = false;
        page.Dialog += (_, dialog) =>
        {
            asked.Add(dialog.Type);
            _ = isLeaving || dialog.Type != DialogType.BeforeUnload ? dialog.AcceptAsync() : dialog.DismissAsync();
        };
        async Task Type(string field, string text)
        {
            await page.Locator(field).ClickAsync(); // Browsers only ask when the user did something on the page
            await page.Locator(field).FillAsync(text);
        }
        var link = page.Locator("a[href='/recent' i]").First;

        // Staying keeps what was typed, and it can still be saved without a question
        await Type("#task-description", "typed");
        await link.ClickAsync();
        await WaitFor(() => Task.FromResult(asked.Count == 1));
        await Expect(page.Locator("#task-description")).ToHaveValueAsync("typed");
        await page.Locator("#task-form .btn-save").ClickAsync();
        await WaitFor(async () => await app.Database.Get<string>("select description from project_tasks where id = $1", taskId) == "typed");
        Assert.Equal([DialogType.BeforeUnload], asked);

        // Nothing changed, or changed back
        _ = await page.GotoAsync($"/projects/tasks/{taskId}");
        await Type("#task-description", "other");
        await Type("#task-description", "typed");
        await link.ClickAsync();
        await page.WaitForURLAsync(new Regex("/recent$", RegexOptions.IgnoreCase));
        _ = Assert.Single(asked);

        // Leaving
        _ = await page.GotoAsync($"/projects/tasks/{taskId}");
        await Type("#task-description", "other");
        isLeaving = true;
        await link.ClickAsync();
        await page.WaitForURLAsync(new Regex("/recent$", RegexOptions.IgnoreCase));
        Assert.Equal(2, asked.Count);
        Assert.Equal("typed", await app.Database.Get<string>("select description from project_tasks where id = $1", taskId));

        // Saving one form loses the changes in another one
        _ = await page.GotoAsync("/settings");
        await Type("#storage-path", "X:\\other");
        await Type("#AppName", "Forever Note 2");
        isLeaving = false;
        await page.Locator("#settings-form .btn-save").ClickAsync();
        await WaitFor(() => Task.FromResult(asked.Count == 3));
        await Expect(page.Locator("#storage-path")).ToHaveValueAsync("X:\\other");
        isLeaving = true;
        _ = await page.GotoAsync("/recent");
        Assert.Equal(4, asked.Count);

        // A window that was closed, a suggestion, and a note, which saves itself
        var noteId = await app.AddNote(NewName());
        _ = await page.GotoAsync($"/notes/note/{noteId}");
        await page.Locator("[data-bs-target='#create-note-modal']").First.ClickAsync();
        await Type("#create-note-modal [name=Title]", "x");
        await page.Locator("#create-note-modal .btn-close").ClickAsync();
        await Expect(page.Locator(".modal-backdrop")).ToHaveCountAsync(0);
        await Type("[name='Note.Title']", "Mine");
        await page.Locator(".alert-add").ClickAsync();
        await Expect(page.Locator("#alert-form .btn-save")).ToBeEnabledAsync();
        _ = await page.GotoAsync("/recent");
        await WaitFor(async () => await app.GetNote<string>(noteId, "title") == "Mine");
        Assert.Equal(4, asked.Count);

        // Deleting asks only once
        _ = await page.GotoAsync($"/projects/tasks/{taskId}");
        await Type("#task-description", "other");
        await page.Locator("button", new() { HasText = "Delete Task" }).ClickAsync();
        await WaitFor(async () => await app.Database.Get<bool>("select deleted_on_utc is not null from project_tasks where id = $1", taskId));
        Assert.DoesNotContain(DialogType.BeforeUnload, asked.Skip(4));
    }
}
