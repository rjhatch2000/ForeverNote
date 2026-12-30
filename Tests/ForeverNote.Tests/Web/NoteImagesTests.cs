using ForeverNote.Tests.Infrastructure;
using System.Net;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

public class NoteImagesTests(App app)
{
    private Task<string?> GetPictureIds(string noteId) => app.Database.Get<string>(
        "select string_agg(x ->> 'PictureId', ',') from notes, jsonb_array_elements(note_pictures) x where id = $1", noteId);

    [Theory]
    [InlineData(SkiaSharp.SKEncodedImageFormat.Png, "image/png")]
    [InlineData(SkiaSharp.SKEncodedImageFormat.Jpeg, "image/jpeg")]
    [InlineData(SkiaSharp.SKEncodedImageFormat.Webp, "image/webp")]
    public async Task Add_change_and_remove(SkiaSharp.SKEncodedImageFormat format, string type)
    {
        var id = await app.AddNote(NewName());
        var content = CreateImage(30, 20, format);

        // The name can be anything
        using var added = await app.Client.PostFile($"/notes/images/{id}", "file", content, "photo.txt");
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);
        var url = $"/notes/images/{id}/{await GetPictureIds(id)}";
        using var image = await app.Client.Get(url);
        Assert.Equal(type, image.Content.Headers.ContentType?.MediaType);
        Assert.Equal(content, await image.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));

        using var updated = await app.Client.Post($"{url}/update", new() { ["title"] = "A <b>title</b>", ["description"] = "" });
        Assert.Equal(HttpStatusCode.NoContent, updated.StatusCode);
        Assert.Contains("A &lt;b&gt;title&lt;/b&gt;", await app.Client.GetPage($"/notes/note/{id}"));

        using var removed = await app.Client.Post($"{url}/remove", []);
        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
        using var gone = await app.Client.Get(url);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [Fact]
    public async Task Other_files_are_refused()
    {
        var id = await app.AddNote(NewName());

        foreach (var content in new[] { "<svg onload=\"alert(1)\"></svg>"u8.ToArray(), [], "GIF"u8.ToArray() })
        {
            using var response = await app.Client.PostFile($"/notes/images/{id}", "file", content, "photo.png");
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
        Assert.Null(await GetPictureIds(id));
    }

    [Fact]
    public async Task An_image_is_only_for_its_own_note_and_after_signing_in()
    {
        var id = await app.AddNote(NewName());
        var other = await app.AddNote(NewName());
        _ = await app.Client.PostFile($"/notes/images/{id}", "file", CreateImage(10, 10), "a.png");
        var pictureId = await GetPictureIds(id);

        using var wrongNote = await app.Client.Get($"/notes/images/{other}/{pictureId}");
        Assert.Equal(HttpStatusCode.NotFound, wrongNote.StatusCode);
        using var visitor = app.CreateClient();
        using var signedOut = await visitor.Get($"/notes/images/{id}/{pictureId}");
        Assert.Equal(HttpStatusCode.Redirect, signedOut.StatusCode);
    }

    [Fact]
    public async Task Images_added_at_the_same_time_are_all_kept()
    {
        var id = await app.AddNote(NewName());
        _ = await app.Client.Get("/tags");

        _ = await Task.WhenAll(Enumerable.Range(1, 6).Select(x =>
            app.Client.PostFile($"/notes/images/{id}", "file", CreateImage(10 + x, 10), $"{x}.png")));

        Assert.Equal(6, (await GetPictureIds(id))!.Split(',').Length);
    }
}
