using System.Net;
using System.Text;
using System.Text.Json;
using ForeverNote.Tests.Infrastructure;
using static ForeverNote.Tests.Infrastructure.AppExtensions;

namespace ForeverNote.Tests.Web
{
    public class ApiKeyTests(App app)
    {
        private Task<string> CreateKey(string name, bool hasFullAccess) => app.AddKey(name, hasFullAccess);

        private Task<HttpResponseMessage> Send(HttpMethod method, string url, string? key, object? body = null) => Client.Api(app.Address, method, url, key, body);

        [Fact]
        public async Task A_key_that_can_add_notes_can_do_nothing_else()
        {
            var name = NewName("Key");
            var key = await CreateKey(name, hasFullAccess: false);
            Assert.DoesNotContain(key, await app.Client.GetPage("/settings/api-keys"));
            Assert.Equal(0L, await app.Database.Get<long>("select count(*) from api_keys where api_keys::text like '%' || $1 || '%'", key[3..]));

            var notebookId = await app.AddNotebook(NewName());
            var title = NewName();
            using (var added = await Send(HttpMethod.Post, "/api/Note/CreateNote", key, new
            {
                title, body = "<p>clip<script>alert(1)</script></p>", bodyIsHtml = true, notebookId, tags = new[] { "web" },
            }))
                Assert.Equal(HttpStatusCode.OK, added.StatusCode);
            var id = (await app.Database.Get<string>("select id from notes where title = $1", title))!;
            Assert.Equal("<p>clip</p>", await app.GetNote<string>(id, "body"));
            Assert.Equal(notebookId, await app.GetNote<string>(id, "notebook_id"));
            using (var check = await Send(HttpMethod.Get, "/api/Key", key))
                Assert.Equal(name, JsonDocument.Parse(await check.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement.GetProperty("name").GetString());
            using (var notebooks = await Send(HttpMethod.Get, "/api/Notebook/GetNotebookHierarchy", key))
                Assert.Equal(HttpStatusCode.OK, notebooks.StatusCode);

            foreach (var (method, url) in new[]
            {
                (HttpMethod.Get, $"/api/Note/GetNoteById/{id}"), (HttpMethod.Get, "/api/Note/GetNotes"), (HttpMethod.Get, "/api/Trash/GetNotes"),
                (HttpMethod.Get, "/api/Alert"), (HttpMethod.Post, "/api/Alert/x/dismiss?ring=1"),
                (HttpMethod.Put, "/api/Note/UpdateNote"), (HttpMethod.Delete, $"/api/Note/DeleteNote?key={id}"),
                (HttpMethod.Post, "/api/Notebook/CreateNotebook"), (HttpMethod.Delete, $"/api/Notebook/DeleteNotebook?key={notebookId}"),
            })
            {
                using var response = await Send(method, url, key, method == HttpMethod.Get ? null : new { id });
                Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{method} {url} gave {response.StatusCode}");
            }

            // Without the row it doesn't work anymore
            var keyId = await app.Database.Get<string>("select id from api_keys where name = $1", name);
            _ = await app.Client.Post("/settings/api-keys/delete", new() { ["id"] = keyId! });
            using var deleted = await Send(HttpMethod.Get, "/api/Key", key);
            Assert.Equal(HttpStatusCode.Unauthorized, deleted.StatusCode);
        }

        [Fact]
        public async Task A_key_that_can_see_alerts_still_can_not_read_notes()
        {
            var title = NewName();
            var id = await app.AddNote(title, "the secret text");
            // In the browser only, or another test could get an email
            var alert = await app.AddAlert(id, DateTime.UtcNow.AddSeconds(1), "message", delivery: 2);
            await Task.Delay(1100, TestContext.Current.CancellationToken);
            var name = NewName("Alerts");
            var key = await app.AddKey(name, canSeeAlerts: true);

            using var response = await Send(HttpMethod.Get, "/api/Alert", key);
            var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.DoesNotContain("secret", text);
            var found = JsonDocument.Parse(text).RootElement.GetProperty("alerts").EnumerateArray().Single(x => x.GetProperty("id").GetString() == alert);
            Assert.Equal((title, "message"), (found.GetProperty("title").GetString(), found.GetProperty("message").GetString()));
            var ring = found.GetProperty("ring").GetString();
            using (var shown = await Send(HttpMethod.Post, $"/api/Alert/{alert}/shown?ring={ring}", key, new { }))
                Assert.Equal(HttpStatusCode.OK, shown.StatusCode);
            Assert.True(await app.Database.Get<bool>("select is_ringing and shown_on_utc is not null from note_alerts where id = $1", alert));
            using (var dismissed = await Send(HttpMethod.Post, $"/api/Alert/{alert}/dismiss?ring={ring}", key, new { }))
                Assert.Equal(HttpStatusCode.OK, dismissed.StatusCode);
            Assert.False(await app.Database.Get<bool>("select is_ringing from note_alerts where id = $1", alert));
            using (var note = await Send(HttpMethod.Get, $"/api/Note/GetNoteById/{id}", key))
                Assert.Equal(HttpStatusCode.Forbidden, note.StatusCode);

            // It can be taken away
            var keyId = await app.Database.Get<string>("select id from api_keys where name = $1", name);
            _ = await app.Client.Post("/settings/api-keys/alerts", new() { ["id"] = keyId!, ["canSeeAlerts"] = "false" });
            using var after = await Send(HttpMethod.Get, "/api/Alert", key);
            Assert.Equal(HttpStatusCode.Forbidden, after.StatusCode);
        }

        [Fact]
        public async Task A_key_for_everything_keeps_what_the_program_does_not_send()
        {
            var key = await CreateKey(NewName("Full"), hasFullAccess: true);
            var id = await app.AddNote(NewName(), "text", tags: "kept");
            var created = await app.GetNote<DateTime>(id, "created_on_utc");

            using var response = await Send(HttpMethod.Put, "/api/Note/UpdateNote", key, new { id, title = "Changed", body = "new" });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("new", await app.GetNote<string>(id, "body"));
            Assert.Equal(created, await app.GetNote<DateTime>(id, "created_on_utc"));
            Assert.Equal(1, await app.GetNote<int>(id, "cardinality(note_tags)"));
            // Only for the API
            using var page = await Send(HttpMethod.Get, "/notes", key);
            Assert.Equal(HttpStatusCode.Redirect, page.StatusCode);
        }

        [Fact]
        public async Task Changing_a_notebook_keeps_its_picture_and_the_Inbox()
        {
            var key = await CreateKey(NewName("Full"), hasFullAccess: true);
            var name = NewName();
            var id = await app.AddNotebook(name);
            _ = await app.Client.PostFile("/Notebooks/EditNotebook", "Picture", CreateImage(20, 20), "p.png", new() { ["NotebookId"] = id, ["Name"] = name });
            var pictureId = await app.GetNotebook<string>(id, "picture_id");
            Assert.False(string.IsNullOrEmpty(pictureId));
            var inboxId = (await app.GetNote<string>(await app.AddNote(NewName()), "notebook_id"))!;

            using var changed = await Send(HttpMethod.Put, "/api/Notebook/UpdateNotebook", key, new { id, name = name + " 2" });
            using var inbox = await Send(HttpMethod.Put, "/api/Notebook/UpdateNotebook", key, new { id = inboxId, name = "Inbox", description = "changed" });

            Assert.Equal(name + " 2", await app.GetNotebook<string>(id, "name"));
            Assert.Equal(pictureId, await app.GetNotebook<string>(id, "picture_id"));
            Assert.Equal("changed", await app.GetNotebook<string>(inboxId, "description"));
            Assert.True(await app.GetNotebook<bool>(inboxId, "is_inbox"));
            Assert.Equal(-999, await app.GetNotebook<int>(inboxId, "display_order"));
        }

        [Fact]
        public async Task Trash_and_delete_with_a_key()
        {
            var key = await CreateKey(NewName("Full"), hasFullAccess: true);
            var name = NewName();
            using (var created = await Send(HttpMethod.Post, "/api/Notebook/CreateNotebook", key, new { name }))
                Assert.Equal(HttpStatusCode.OK, created.StatusCode);
            var notebookId = (await app.Database.Get<string>("select id from notebooks where name = $1", name))!;
            var trashed = await app.AddNote(NewName(), notebookId: notebookId);
            var deleted = await app.AddNote(NewName(), notebookId: notebookId);
            var left = await app.AddNote(NewName(), notebookId: notebookId);

            using (await Send(HttpMethod.Delete, $"/api/Note/SoftDeleteNote?key={trashed}", key))
                Assert.True(await app.GetNote<bool>(trashed, "is_deleted"));
            using (await Send(HttpMethod.Delete, $"/api/Note/DeleteNote?key={deleted}", key))
                Assert.Null(await app.GetNote<string>(deleted, "id"));
            // The notes in it go to the trash
            using (await Send(HttpMethod.Delete, $"/api/Notebook/DeleteNotebook?key={notebookId}", key))
                Assert.Null(await app.GetNotebook<string>(notebookId, "id"));
            Assert.True(await app.GetNote<bool>(left, "is_deleted"));
        }

        [Fact]
        public async Task What_does_not_exist_or_is_not_complete()
        {
            var key = await CreateKey(NewName("Full"), hasFullAccess: true);
            foreach (var (method, url, body, expected) in new (HttpMethod, string, object?, HttpStatusCode)[]
            {
                (HttpMethod.Get, "/api/Note/GetNoteById/nope", null, HttpStatusCode.NotFound),
                (HttpMethod.Put, "/api/Note/UpdateNote", new { id = "nope", title = "x" }, HttpStatusCode.NotFound),
                (HttpMethod.Put, "/api/Note/UpdateNotePinStatus", new { id = "nope" }, HttpStatusCode.NotFound),
                (HttpMethod.Delete, "/api/Note/SoftDeleteNote?key=nope", null, HttpStatusCode.NotFound),
                (HttpMethod.Delete, "/api/Note/DeleteNote?key=nope", null, HttpStatusCode.NotFound),
                (HttpMethod.Get, "/api/Notebook/GetNotebookById/nope", null, HttpStatusCode.NotFound),
                (HttpMethod.Put, "/api/Notebook/UpdateNotebook", new { id = "nope" }, HttpStatusCode.NotFound),
                (HttpMethod.Delete, "/api/Notebook/DeleteNotebook?key=nope", null, HttpStatusCode.NotFound),
                (HttpMethod.Post, "/api/Note/CreateNote", new { title = " " }, HttpStatusCode.BadRequest),
                (HttpMethod.Post, "/api/Notebook/CreateNotebook", new { }, HttpStatusCode.BadRequest),
            })
            {
                using var response = await Send(method, url, key, body);
                Assert.True(response.StatusCode == expected, $"{method} {url} gave {response.StatusCode}");
            }
        }

        [Fact]
        public async Task Without_a_key_that_works_the_API_is_closed()
        {
            foreach (var key in new[] { null, "nope", "fn_" + new string('a', 43) })
            {
                foreach (var url in new[] { "/api/Key", "/api/Note/GetNotes", "/api/Notebook/GetNotebooks", "/api/Trash/GetCount", "/api/Alert", "/api/Task/GetChoices" })
                {
                    using var response = await Send(HttpMethod.Get, url, key);
                    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
                }
            }
        }

        [Fact]
        public async Task Another_website_can_not_use_the_login_of_the_browser()
        {
            var title = NewName();

            // The cookie, but no token
            using var response = await app.Client.Http.PostAsync("/api/Note/CreateNote",
                new StringContent($"{{\"title\":\"{title}\"}}", Encoding.UTF8, "application/json"), TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(0L, await app.Database.Get<long>("select count(*) from notes where title = $1", title));
        }
    }
}
