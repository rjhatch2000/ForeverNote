using ForeverNote.Tests.Infrastructure;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

public class FileTests(App app, Infrastructure.Browser browser)
{
    [Fact]
    public async Task Add_play_and_remove()
    {
        var id = await app.AddNote(NewName());
        await using var page = await browser.Open(app, $"/notes/note/{id}");

        await page.Locate("#note-files-input").SetInputFilesAsync(new Microsoft.Playwright.FilePayload[]
        {
            new() { Name = "tone.wav", MimeType = "audio/wav", Buffer = CreateSound() },
            new() { Name = "broken.mp4", MimeType = "video/mp4", Buffer = [1, 2, 3, 4] },
            new() { Name = "empty.txt", MimeType = "text/plain", Buffer = [] },
            new() { Name = "archive.zip", MimeType = "application/zip", Buffer = [5, 6] },
        });
        await Expect(page.Locate(".note-file")).ToHaveCountAsync(3);
        await Expect(page.Locate(".file-error")).ToHaveTextAsync("empty.txt: The file is empty.");
        await Expect(page.Locate(".file-add")).ToHaveTextAsync("Add Files");

        // It plays, and can jump
        await page.Locate(".note-file audio").EvaluateAsync("x => x.play()");
        await page.Page.WaitForFunctionAsync("(() => { const x = document.querySelector('.note-file audio'); return x.duration === 2 && x.currentTime > .2; })()");
        await page.Locate(".note-file audio").EvaluateAsync("x => { x.pause(); x.currentTime = 1.5; }");
        await page.Page.WaitForFunctionAsync("(() => { const x = document.querySelector('.note-file audio'); return !x.seeking && x.currentTime === 1.5; })()");

        await page.Locate(".note-file video").EvaluateAsync("x => { x.play().catch(() => { }); }");
        var broken = page.Locate(".note-file", "broken.mp4");
        await Expect(broken.Locator(".file-unplayable")).ToBeVisibleAsync();
        await Expect(broken.Locator("video")).ToBeHiddenAsync();

        var download = await page.Page.RunAndWaitForDownloadAsync(() => page.Locate(".note-file", "archive.zip").GetByTitle("Download").ClickAsync());
        Assert.Equal("archive.zip", download.SuggestedFilename);
        Assert.Equal([5, 6], await File.ReadAllBytesAsync(await download.PathAsync(), TestContext.Current.CancellationToken));

        await broken.Locator(".file-remove").ClickAsync();
        await Expect(page.Locate(".note-file")).ToHaveCountAsync(2);
        _ = Assert.Single(page.Dialogs);
        Assert.Equal(2L, await app.Database.Get<long>("select count(*) from note_files where note_id = $1", id));
    }

    [Fact]
    public async Task Dropped_images_go_to_the_images_and_the_rest_to_the_files()
    {
        var id = await app.AddNote(NewName());
        await using var page = await browser.Open(app, $"/notes/note/{id}");

        await page.Page.EvaluateAsync("""
            (image) => {
                const data = new DataTransfer();
                data.items.add(new File([Uint8Array.from(atob(image), x => x.charCodeAt(0))], 'photo.png', { type: 'image/png' }));
                data.items.add(new File(['%PDF-1.4'], 'report.pdf', { type: 'application/pdf' }));
                document.querySelector('h2').dispatchEvent(new DragEvent('drop', { dataTransfer: data, bubbles: true, cancelable: true }));
            }
            """, Convert.ToBase64String(CreateImage(20, 20)));

        await Expect(page.Locate(".note-image")).ToHaveCountAsync(1);
        await Expect(page.Locate(".note-file")).ToHaveCountAsync(1);
        await Expect(page.Locate(".note-file a").First).ToHaveTextAsync("report.pdf");
        await Expect(page.Locate(".image-error")).ToBeEmptyAsync();
    }
}
