using ForeverNote.Tests.Infrastructure;
using System.Text.RegularExpressions;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser
{
    /// <summary>
    /// The app on phones, tablets and computers, in portrait and in landscape. Every device has its own class, because those
    /// run at the same time.
    /// </summary>
    public abstract class ScreenTests(App app, Infrastructure.Browser browser, Screen device)
    {
        [Theory]
        [InlineData(Orientation.Portrait)]
        [InlineData(Orientation.Landscape)]
        public async Task Every_page_fits(Orientation orientation)
        {
            var notebookId = await app.AddNotebook(NewName(new string('n', 60)), description: "A description");
            var noteId = await app.AddHtmlNote(NewName(new string('t', 60)), $"<p>{new string('x', 200)}</p><ul class=\"checklist\"><li data-due=\"2031-02-03\">{new string('y', 80)}</li></ul>", notebookId);
            _ = await app.AddRecording(noteId, new string('r', 100));
            _ = await app.AddFile(noteId, new string('f', 100) + ".mp4", [1]);
            _ = await app.AddAlert(noteId, new(2090, 1, 1), new string('a', 100), "2w");
            var projectId = await app.AddProject(NewName(new string('p', 60)), new() { ["description"] = new string('d', 200), ["notebookId"] = notebookId, ["priority"] = "Urgent" });
            var insideId = await app.AddProject(NewName(new string('i', 60)), new() { ["parentId"] = projectId, ["status"] = "OnHold" });
            var deepId = await app.AddProject(NewName(new string('j', 60)), new() { ["parentId"] = insideId });
            var taskId = await app.AddTask(NewName(new string('k', 100)), projectId, "Urgent", "XXL");
            _ = await app.AddTask(NewName(new string('l', 100)));
            await app.SetTask(taskId, "setdue", "dueOn", "2020-01-01");
            _ = await app.AddTasksFromNote(noteId, new string('z', 100));
            _ = await app.Client.Post("/projects/tasks/linknote", new() { ["id"] = taskId, ["noteId"] = noteId });
            var deletedId = await app.AddProject(NewName(new string('q', 60)));
            _ = await app.Client.Post("/projects/delete", new() { ["id"] = deletedId });
            await using var page = await browser.Open(app, "/", device.In(orientation));

            foreach (var url in new[]
            {
                "/", "/notes", $"/notes/note/{noteId}", "/recent", "/search?q=xxx", "/notebooks", $"/notebooks/notebook/{notebookId}", $"/notebooks/notebook/{notebookId}/{noteId}",
                "/pinned", "/tags", "/tasks", "/projects", "/projects/new", "/projects/import", "/tasks/daily", "/tasks/waiting", "/tasks/grid", "/tasks/time", "/tasks/review", "/tasks/rewards", "/tasks/board", "/reports", "/print/daily", "/print/tasks", $"/print/project/{projectId}", "/tasks/review/finished", "/hat", "/hat/new", "/hat/coin", "/hat/bingo", $"/projects/{projectId}", $"/projects/{projectId}/edit", $"/projects/{deepId}", $"/projects/{deepId}/edit", $"/projects/tasks/{taskId}", "/search?q=ppp", "/search?q=kkk", "/alerts", "/trash", "/settings", "/settings/api-keys", "/settings/accounts", "/settings/roles", "/settings/roles/new", "/settings/roles/support", "/settings/log", "/settings/emails", "/settings/email-texts", "/settings/email-texts/Inactivity", "/settings/invitations", "/scheduletasks", "/Notes/Import", "/Account/ChangePassword", "/Account/Delete",
            })
            {
                var response = await page.Page.GotoAsync(url);
                Assert.True(response!.Ok, $"{url} gave {response.Status}");
                await page.AssertFits();
            }
        }

        [Theory]
        [InlineData(Orientation.Portrait)]
        [InlineData(Orientation.Landscape)]
        public async Task Sign_in(Orientation orientation)
        {
            await using var page = await browser.Open(app, "/", device.In(orientation), isSignedIn: false);

            await page.AssertFits();
            await page.AssertInScreen(page.Locate("input[type=password]"));
            await page.AssertInScreen(page.Locate("button[type=submit]"));
        }

        [Theory]
        [InlineData(Orientation.Portrait)]
        [InlineData(Orientation.Landscape)]
        public async Task The_menu_opens_and_all_of_it_can_be_reached(Orientation orientation)
        {
            await using var page = await browser.Open(app, "/tags", device.In(orientation));
            var menu = page.Locate(".app-sidebar");

            // It is in front of the page when there is no room next to it
            if (page.Screen.Width < 992)
            {
                await Expect(menu).Not.ToBeInViewportAsync();
                await page.Press(page.Locate("[data-lte-toggle=sidebar]"));
            }
            await Expect(menu).ToBeInViewportAsync(new() { Ratio = 0.95f });

            var last = menu.Locator(".sidebar-menu > .nav-item > .nav-link").Last;
            await page.AssertInScreen(last);
            await page.Press(menu.Locator("a[href='/trash' i]"));

            await page.Page.WaitForURLAsync(new Regex("/trash$", RegexOptions.IgnoreCase), new() { Timeout = 5000 });
            await page.AssertFits();
        }

        [Theory]
        [InlineData(Orientation.Portrait)]
        [InlineData(Orientation.Landscape)]
        public async Task Write_a_note_and_turn_the_screen(Orientation orientation)
        {
            var id = await app.AddNote(NewName());
            await using var page = await browser.Open(app, $"/notes/note/{id}", device.In(orientation));

            await page.Press(page.Editor);
            await page.Page.Keyboard.TypeAsync("first");
            await page.Turn();
            await page.Page.Keyboard.TypeAsync(" second");

            await page.AssertFits();
            foreach (var button in await page.Locate(".note-toolbar button:visible").AllAsync())
                await page.AssertInScreen(button);
            await page.WaitUntilSaved();
            Assert.Equal("first second", await app.GetNote<string>(id, "body_text"));
        }

        [Theory]
        [InlineData(Orientation.Portrait)]
        [InlineData(Orientation.Landscape)]
        public async Task Choose_a_due_date(Orientation orientation)
        {
            var id = await app.AddHtmlNote(NewName(), "<ul class=\"checklist\"><li>milk</li></ul>");
            await using var page = await browser.Open(app, $"/notes/note/{id}", device.In(orientation));
            await page.Press(page.Editor.Locator("li"));
            await page.Press(page.Locate(".note-toolbar button[aria-label^='Due date']"));

            await Expect(page.Locate(".due-picker")).ToBeVisibleAsync();
            await page.AssertFits();
            foreach (var button in await page.Locate(".due-picker button:visible").AllAsync())
                await page.AssertInScreen(button);
            await page.Press(page.Locate(".due-picker button", "Tomorrow"));

            await page.WaitUntilSaved();
            Assert.Contains("data-due=", await app.GetNote<string>(id, "body"));
        }

        [Theory]
        [InlineData(Orientation.Portrait)]
        [InlineData(Orientation.Landscape)]
        public async Task Edit_a_notebook(Orientation orientation)
        {
            var id = await app.AddNotebook(NewName());
            var name = NewName("Renamed");
            await using var page = await browser.Open(app, $"/notebooks/notebook/{id}", device.In(orientation));

            await page.Press(page.Locate("[data-bs-target='#edit-notebook-modal']"));
            var form = page.Locate("#edit-notebook-modal");
            await page.AssertInScreen(form.Locator("[name=Name]"));
            await form.Locator("[name=Name]").FillAsync(name);
            await page.AssertInScreen(form.Locator("button[type=submit]"));
            await page.Press(form.Locator("button[type=submit]"));

            await Expect(page.Locate("h2").First).ToHaveTextAsync(name);
        }

        [Theory]
        [InlineData(Orientation.Portrait)]
        [InlineData(Orientation.Landscape)]
        public async Task A_long_title_uses_the_room(Orientation orientation)
        {
            var id = await app.AddNote(NewName(string.Join(' ', Enumerable.Repeat("word", 40))));
            await using var page = await browser.Open(app, $"/notes/note/{id}", device.In(orientation));

            var title = (await page.Locate(".app-content-header h2").BoundingBoxAsync())!;
            var buttons = (await page.Locate(".app-content-header .text-end .btn").First.BoundingBoxAsync())!;
            // Next to the title, or below it
            var room = buttons.Y < title.Y + title.Height ? buttons.X - title.X : page.Screen.Width;
            Assert.True(title.Width > room - 40, $"The title is {title.Width:0} wide, and there is room for {room:0}.");
        }

        [Theory]
        [InlineData(Orientation.Portrait)]
        [InlineData(Orientation.Landscape)]
        public async Task Record_a_sound(Orientation orientation)
        {
            var id = await app.AddNote(NewName());
            await using var page = await browser.Open(app, $"/notes/note/{id}", device.In(orientation));

            await page.Press(page.Locate(".recorder-start"));
            await Expect(page.Locate(".recorder-time")).ToHaveTextAsync("0:01");
            foreach (var button in await page.Locate(".recorder-active button").AllAsync())
                await page.AssertInScreen(button);
            await page.Press(page.Locate(".recorder-stop"));

            await page.AssertInScreen(page.Locate(".note-recording audio"));
            await page.AssertInScreen(page.Locate(".recording-title"));
            await page.AssertInScreen(page.Locate(".recording-remove"));
            await page.AssertFits();
        }

        [Theory]
        [InlineData(Orientation.Portrait)]
        [InlineData(Orientation.Landscape)]
        public async Task Make_a_voice_note_and_add_a_file(Orientation orientation)
        {
            await using var page = await browser.Open(app, "/", device.In(orientation));

            await page.AssertInScreen(page.Locate("button", "Voice Note"));
            await page.Press(page.Locate("button", "Voice Note"));
            await Expect(page.Locate(".recorder-time")).ToHaveTextAsync("0:01");
            await Expect(page.Locate(".recorder-stop")).ToBeInViewportAsync(new() { Ratio = 1 });
            await page.Press(page.Locate(".recorder-stop"));
            await Expect(page.Locate(".note-recording")).ToHaveCountAsync(1);

            await page.Locate("#note-files-input").SetInputFilesAsync(new Microsoft.Playwright.FilePayload { Name = "a long name of a tone.wav", MimeType = "audio/wav", Buffer = CreateSound() });
            await page.AssertInScreen(page.Locate(".note-file audio"));
            await page.AssertInScreen(page.Locate(".file-remove"));
            await page.AssertInScreen(page.Locate(".file-add"));
            await page.AssertFits();
        }

        [Theory]
        [InlineData(Orientation.Portrait)]
        [InlineData(Orientation.Landscape)]
        public async Task Add_an_alert(Orientation orientation)
        {
            var id = await app.AddNote(NewName());
            await using var page = await browser.Open(app, $"/notes/note/{id}", device.In(orientation));

            await page.Press(page.Locate(".alert-add"));
            await page.Locate("#alert-time").FillAsync("2090-02-03T09:00");
            await page.AssertInScreen(page.Locate("#alert-delivery"));
            await page.AssertInScreen(page.Locate("#alert-form [type=submit]"));
            await page.Press(page.Locate("#alert-form [type=submit]"));

            await page.AssertInScreen(page.Locate(".note-alert .alert-edit"));
            await page.AssertInScreen(page.Locate(".note-alert .alert-remove"));
            await page.AssertFits();
        }

        [Theory]
        [InlineData(Orientation.Portrait)]
        [InlineData(Orientation.Landscape)]
        public async Task Look_at_an_image(Orientation orientation)
        {
            var id = await app.AddNote(NewName());
            // Larger than every screen
            _ = await app.Client.PostFile($"/notes/images/{id}", "file", CreateImage(2400, 2400), "a.png");
            await using var page = await browser.Open(app, $"/notes/note/{id}", device.In(orientation));

            await page.Press(page.Locate(".note-image a").First);
            await Expect(page.Locate("#note-image-viewer")).ToBeVisibleAsync();
            _ = await page.Page.WaitForFunctionAsync("document.querySelector('.viewer-image').naturalWidth > 0");

            await page.AssertInScreen(page.Locate(".viewer-image"));
            await page.AssertInScreen(page.Locate(".viewer-description"));
            await page.Turn();
            await page.AssertInScreen(page.Locate(".viewer-image"));
            await page.Press(page.Locate("#note-image-viewer .btn-close"));
            await Expect(page.Locate("#note-image-viewer")).ToBeHiddenAsync();
            await page.AssertFits();
        }
    }

    public class SmallPhoneTests(App app, Infrastructure.Browser browser) : ScreenTests(app, browser, new(320, 568, IsTouch: true));

    public class PhoneTests(App app, Infrastructure.Browser browser) : ScreenTests(app, browser, new(390, 844, IsTouch: true));

    public class TabletTests(App app, Infrastructure.Browser browser) : ScreenTests(app, browser, new(768, 1024, IsTouch: true));

    public class ComputerTests(App app, Infrastructure.Browser browser) : ScreenTests(app, browser, new(1080, 1920, IsTouch: false));
}
