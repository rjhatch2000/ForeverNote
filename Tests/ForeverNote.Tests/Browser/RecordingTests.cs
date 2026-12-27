using ForeverNote.Tests.Infrastructure;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

public class RecordingTests(App app, Infrastructure.Browser browser)
{
    private Task<int> GetDuration(string noteId) => app.Database.Get<int>("select duration_seconds from note_recordings where note_id = $1", noteId);

    private Task<long> Count(string noteId) => app.Database.Get<long>("select count(*) from note_recordings where note_id = $1", noteId);

    private static async Task Record(TestPage page, int seconds = 1)
    {
        await page.Locate(".recorder-start").ClickAsync();
        // The time of the previous one is still there until then
        await Expect(page.Locate(".recorder-active")).ToBeVisibleAsync();
        await Expect(page.Locate(".recorder-time")).ToHaveTextAsync($"0:0{seconds}");
    }

    [Fact]
    public async Task Record_play_rename_and_remove()
    {
        var id = await app.AddNote(NewName());
        await using var page = await browser.Open(app, $"/notes/note/{id}");
        await Record(page, 3);
        // The microphone beeps
        await page.Page.WaitForFunctionAsync("parseFloat(document.querySelector('.recorder-level > div').style.width) > 5");
        await page.Locate(".recorder-stop").ClickAsync();

        var audio = page.Locate(".note-recording audio");
        await Expect(audio).ToHaveCountAsync(1);
        Assert.InRange(await GetDuration(id), 3, 5);
        Assert.StartsWith("Recording ", await page.Locate(".recording-title").InputValueAsync());

        // It plays from the start, and knows how long it is
        await audio.EvaluateAsync("x => x.play()");
        await page.Page.WaitForFunctionAsync("(() => { const x = document.querySelector('audio'); return x.duration > 2 && x.duration < 6 && x.currentTime > .3 && x.currentTime < 2; })()");
        await audio.EvaluateAsync("x => { x.pause(); x.currentTime = 2; }");
        await page.Page.WaitForFunctionAsync("(() => { const x = document.querySelector('audio'); return !x.seeking && Math.abs(x.currentTime - 2) < .1; })()");

        // Enter saves the title, and not the form around it
        await page.Locate(".recording-title").FillAsync("Phone call");
        await page.Locate(".recording-title").PressAsync("Enter");
        await WaitFor(async () => await app.Database.Get<string>("select title from note_recordings where note_id = $1", id) == "Phone call");
        await Expect(audio).ToHaveCountAsync(1);

        await page.Locate(".recording-remove").ClickAsync();
        await Expect(audio).ToHaveCountAsync(0);
        Assert.Equal(0, await Count(id));
    }

    [Fact]
    public async Task A_pause_is_not_recorded()
    {
        var id = await app.AddNote(NewName());
        await using var page = await browser.Open(app, $"/notes/note/{id}");
        await Record(page);

        await page.Locate(".recorder-pause").ClickAsync();
        await Expect(page.Locate(".recorder-pause")).ToHaveTextAsync("Resume");
        await Task.Delay(3000, TestContext.Current.CancellationToken);
        await page.Locate(".recorder-pause").ClickAsync();
        await Expect(page.Locate(".recorder-time")).ToHaveTextAsync("0:02");
        await page.Locate(".recorder-stop").ClickAsync();

        await Expect(page.Locate(".note-recording")).ToHaveCountAsync(1);
        Assert.InRange(await GetDuration(id), 2, 3);
    }

    [Fact]
    public async Task What_could_not_be_saved_is_kept()
    {
        var id = await app.AddNote(NewName());
        await using var page = await browser.Open(app, $"/notes/note/{id}");
        await page.Page.RouteAsync("**/notes/recordings/**", x => x.AbortAsync());
        await Record(page);
        await page.Locate(".recorder-stop").ClickAsync();
        await Expect(page.Locate(".recording-error")).ToContainTextAsync("isn't saved yet");

        // The file is complete
        var download = await page.Page.RunAndWaitForDownloadAsync(() => page.Locate(".recorder-download").ClickAsync());
        Assert.EndsWith(".webm", download.SuggestedFilename);

        await page.Page.UnrouteAsync("**/notes/recordings/**");
        await page.Locate(".recorder-retry").ClickAsync();
        await Expect(page.Locate(".note-recording")).ToHaveCountAsync(1);
        await Expect(page.Locate(".recording-error")).ToBeEmptyAsync();
        Assert.Equal(await File.ReadAllBytesAsync(await download.PathAsync(), TestContext.Current.CancellationToken),
            await app.Database.Get<byte[]>("select content from note_recordings where note_id = $1", id));
    }

    [Fact]
    public async Task Cancel_and_leaving_the_page_ask_first()
    {
        var id = await app.AddNote(NewName());
        await using var page = await browser.Open(app, $"/notes/note/{id}");
        await Record(page);
        await page.Locate(".recorder-cancel").ClickAsync();
        await Expect(page.Locate(".recorder-start")).ToBeVisibleAsync();
        _ = Assert.Single(page.Dialogs);

        await Record(page);
        _ = await page.Page.GotoAsync("/tags");
        Assert.Equal(2, page.Dialogs.Count);
        Assert.Equal(0, await Count(id));
    }

    [Fact]
    public async Task Without_a_microphone_it_says_why()
    {
        var id = await app.AddNote(NewName());
        await using var page = await browser.Open(app, $"/notes/note/{id}", hasMicrophone: false);

        await page.Locate(".recorder-start").ClickAsync();

        await Expect(page.Locate(".recording-error")).ToContainTextAsync("use the microphone");
        await Expect(page.Locate(".recorder-start")).ToBeEnabledAsync();
    }
}
