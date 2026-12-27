using ForeverNote.Tests.Infrastructure;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

public class EditorTests(App app, Infrastructure.Browser browser)
{
    [Fact]
    public async Task Typing_is_saved_by_itself()
    {
        var id = await app.AddNote(NewName(), "1 < 2");
        await using var page = await browser.Open(app, $"/notes/note/{id}");
        await Expect(page.Editor).ToHaveTextAsync("1 < 2");
        Assert.False(await app.GetNote<bool>(id, "body_is_html"));

        await page.Editor.PressAsync("Control+End");
        await page.Page.Keyboard.TypeAsync(" and 3");
        await page.WaitUntilSaved();
        Assert.Equal("1 < 2 and 3", await app.GetNote<string>(id, "body_text"));

        var title = NewName("Other");
        await page.Locate("#Note_Title").FillAsync(title);
        await Expect(page.Locate("#note-page-title")).ToHaveTextAsync(title);
        await page.WaitUntilSaved();
        Assert.Equal(title, await app.GetNote<string>(id, "title"));
    }

    [Fact]
    public async Task A_change_from_elsewhere_is_not_overwritten()
    {
        var title = NewName();
        var id = await app.AddHtmlNote(title, "<p>first</p>");
        await using var page = await browser.Open(app, $"/notes/note/{id}");
        await Expect(page.Editor).ToHaveTextAsync("first");
        _ = await app.SaveNote(id, title, "<p>elsewhere</p>");

        await page.Editor.PressAsync("Control+End");
        await page.Page.Keyboard.TypeAsync(" mine");

        await Expect(page.Locate("#note-conflict")).ToBeVisibleAsync();
        Assert.Equal("<p>elsewhere</p>", await app.GetNote<string>(id, "body"));
    }

    [Fact]
    public async Task Pasting_keeps_the_structure_but_not_the_rest()
    {
        var id = await app.AddNote(NewName());
        await using var page = await browser.Open(app, $"/notes/note/{id}");
        await page.Editor.ClickAsync();

        await page.Editor.EvaluateAsync("""
            (editor) => {
                const data = new DataTransfer();
                data.setData('text/html', '<h2 style="font-size:40px">Title</h2><p onclick="x()">a <b>b</b><script>window.HIT=1</script></p>');
                editor.dispatchEvent(new ClipboardEvent('paste', { clipboardData: data, bubbles: true, cancelable: true }));
            }
            """);

        await page.WaitUntilSaved();
        var body = await app.GetNote<string>(id, "body");
        Assert.Contains("<h2>Title</h2>", body);
        Assert.Contains("a <b>b</b>", body);
        Assert.DoesNotContain("onclick", body);
        Assert.False(await page.Page.EvaluateAsync<bool>("'HIT' in window"));
    }

    [Fact]
    public async Task A_pasted_screenshot_becomes_an_image_of_the_note()
    {
        var id = await app.AddNote(NewName());
        await using var page = await browser.Open(app, $"/notes/note/{id}");
        await page.Editor.ClickAsync();

        await page.Editor.EvaluateAsync("""
            (editor, content) => {
                const data = new DataTransfer();
                data.items.add(new File([Uint8Array.from(atob(content), x => x.charCodeAt(0))], 'image.png', { type: 'image/png' }));
                editor.dispatchEvent(new ClipboardEvent('paste', { clipboardData: data, bubbles: true, cancelable: true }));
            }
            """, Convert.ToBase64String(CreateImage(40, 30)));

        await Expect(page.Locate("#note-images .note-image")).ToHaveCountAsync(1);
        Assert.Equal(1, await app.GetNote<int>(id, "jsonb_array_length(note_pictures)"));

        await page.Locate("#note-images .note-image button").ClickAsync();
        await Expect(page.Locate("#note-images .note-image")).ToHaveCountAsync(0);
        Assert.Contains("Remove this image", Assert.Single(page.Dialogs));
    }
}
