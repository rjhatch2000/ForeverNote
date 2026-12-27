using ForeverNote.Tests.Infrastructure;
using System.Net;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web;

public class ApiImageTests(App app)
{
    [Fact]
    public async Task A_new_note_can_have_images()
    {
        var key = await app.AddKey(NewName("Images"));
        var title = NewName();
        var image = CreateImage(30, 20);

        using var response = await Client.Api(app.Address, HttpMethod.Post, "/api/Note/CreateNote", key, new
        {
            title,
            images = new object?[] { new { title = " Red\0 ", content = image }, new { title = "Not one", content = "<svg onload=alert(1)>"u8.ToArray() }, new { title = "Empty" }, null },
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var id = await app.Database.Get<string>("select id from notes where title = $1", title);
        Assert.Equal(1L, await app.Database.Get<long>("select count(*) from pictures where object_id = $1", id!));
        Assert.Equal("Red", await app.Database.Get<string>("select title_attribute from pictures where object_id = $1", id!));
        var pictureId = await app.Database.Get<string>("select id from pictures where object_id = $1", id!);
        Assert.Contains(pictureId!, await app.Client.GetPage($"/notes/note/{id}"));
    }
}
