using ForeverNote.Tests.Infrastructure;
using Microsoft.Playwright;
using static ForeverNote.Tests.Infrastructure.AppExtensions;
using static Microsoft.Playwright.Assertions;

namespace ForeverNote.Tests.Browser;

public class PluginTests(App app)
{
    // A website with an article, between things that aren't part of it. It is on the address of the app, because the plugin
    // needs a permission for other ones.
    private async Task<string> AddWebsite(string title)
    {
        var name = Guid.NewGuid().ToString("N");
        var folder = Directory.CreateDirectory(Path.Combine(app.Folder, "wwwroot", name)).FullName;
        await File.WriteAllBytesAsync(Path.Combine(folder, "photo.png"), CreateImage(200, 100));
        await File.WriteAllBytesAsync(Path.Combine(folder, "icon.png"), CreateImage(16, 16));
        await File.WriteAllTextAsync(Path.Combine(folder, "drawing.svg"),
            "<svg xmlns='http://www.w3.org/2000/svg' width='120' height='80'><rect width='120' height='80' fill='green'/></svg>");
        var text = string.Concat(Enumerable.Repeat("The river was high that year, and the old bridge, which nobody trusted, moved with the water. ", 6));
        await File.WriteAllTextAsync(Path.Combine(folder, "page.html"), $"""
            <!DOCTYPE html><html><head><title>{title}</title></head><body>
            <nav><a href="/a">Menu one</a> <a href="/b">Menu two</a></nav>
            <article><h1>{title}</h1>
            <p style="color:white" onclick="alert(1)">{text}</p>
            <figure><a href="photo.png"><img src="photo.png" alt="The bridge"></a><figcaption>Seen from the south</figcaption></figure>
            <p>{text} <img src="icon.png" alt=""></p><img src="drawing.svg" alt="A map"><img src="missing.png" alt="Gone">
            <ul class="checklist" id="list"><li id="one">First <a href="more.html">item</a></li><li id="two">Second item</li></ul>
            <p>{text}</p><script>window.x = 1</script></article>
            <footer>Cookies and advertisements</footer></body></html>
            """);
        return $"{app.Address}/{name}/page.html";
    }

    private async Task<string> GetNoteId(string title) =>
        await app.Database.Get<string>("select id from notes where title = $1", title) ?? throw new InvalidOperationException("There is no note.");

    private static Task Save(IPage popup) => popup.Locator("#save").ClickAsync();

    [Fact]
    public async Task Connect_and_save_an_article_with_its_images()
    {
        var title = NewName("The bridge");
        var notebook = NewName("Clips");
        var notebookId = await app.AddNotebook(notebook);
        await using var plugin = await Plugin.Start();
        var website = await plugin.OpenWebsite(await AddWebsite(title));

        // Without a key there is nothing to fill in
        var popup = await plugin.OpenPopup(website);
        await Expect(popup.Locator("#message")).ToContainTextAsync("in the settings");
        await Expect(popup.Locator("#form")).ToBeHiddenAsync();

        var options = await plugin.OpenOptions();
        await options.Locator("#address").FillAsync(app.Address + "/notes");
        await options.Locator("#key").FillAsync("fn_wrong");
        await options.Locator("button[type=submit]").ClickAsync();
        await Expect(options.Locator("#message")).ToContainTextAsync("doesn't accept the key");
        await options.Locator("#address").FillAsync("http://example.org");
        await options.Locator("button[type=submit]").ClickAsync();
        await Expect(options.Locator("#message")).ToContainTextAsync("https");
        await plugin.Connect(app, await app.AddKey(NewName("Plugin")));

        popup = await plugin.OpenPopup(website);
        await Expect(popup.Locator("#title")).ToHaveValueAsync(title);
        await Expect(popup.Locator("input[value=article]")).ToBeCheckedAsync();
        await Expect(popup.Locator("input[value=selection]")).ToBeDisabledAsync();
        await Expect(popup.Locator("#preview")).ToContainTextAsync("The river was high");
        await Expect(popup.Locator("#images-label")).ToContainTextAsync("(3)");
        _ = await popup.Locator("#notebook").SelectOptionAsync(notebookId);
        await popup.Locator("#tags").FillAsync("rivers, , history");
        await Save(popup);
        await Expect(popup.Locator("#message")).ToContainTextAsync("Saved, but without 1 of the images");

        var id = await GetNoteId(title);
        var body = (await app.GetNote<string>(id, "body"))!;
        Assert.StartsWith("<p>From <a href=\"" + website.Url, body);
        Assert.Contains("<div>Seen from the south</div>", body);
        foreach (var part in new[] { "Menu one", "advertisements", "style=", "onclick", "checklist", "<img", "window.x" })
            Assert.DoesNotContain(part, body);
        Assert.Equal(notebookId, await app.GetNote<string>(id, "notebook_id"));
        Assert.Equal(2, await app.GetNote<int>(id, "cardinality(note_tags)"));
        // Not the icon, and the drawing as an image that the app can store
        Assert.Equal("A map|image/png, The bridge|image/png", await app.Database.Get<string>(
            "select string_agg(title_attribute || '|' || mime_type, ', ' order by title_attribute) from pictures where object_id = $1", id));
        Assert.Equal($"{app.Address}/notes/note/{id}", await popup.Locator("#open").GetAttributeAsync("href"));

        // The website didn't change, and the next note goes to the same notebook
        Assert.Equal(4, await website.Locator("img").CountAsync());
        popup = await plugin.OpenPopup(website);
        await Expect(popup.Locator("#notebook")).ToHaveValueAsync(notebookId);
    }

    [Fact]
    public async Task Save_a_page_as_a_task()
    {
        var title = NewName("Read about the bridge");
        var project = NewName("Bridges");
        var projectId = await app.AddProject(project);
        await using var plugin = await Plugin.Start();
        await plugin.Connect(app, await app.AddKey(NewName("Plugin")));
        var website = await plugin.OpenWebsite(await AddWebsite(NewName("Website")));
        await website.EvaluateAsync("getSelection().setBaseAndExtent(one.firstChild, 0, two.firstChild, 6)");

        var popup = await plugin.OpenPopup(website);
        await Expect(popup.Locator("#description")).ToBeHiddenAsync();
        await popup.Locator("input[value=task]").CheckAsync();
        await Expect(popup.Locator("#notebook")).ToBeHiddenAsync();
        await Expect(popup.Locator("#description")).ToHaveValueAsync($"First item Second\n\n{website.Url}");
        await popup.Locator("#title").FillAsync(title);
        _ = await popup.Locator("#project").SelectOptionAsync(projectId);
        _ = await popup.Locator("#priority").SelectOptionAsync("Next");
        _ = await popup.Locator("#effort").SelectOptionAsync(new SelectOptionValue { Label = "XS (15 min)" });
        await popup.Locator("#due").FillAsync("2031-02-03");
        await popup.Locator("#todo").CheckAsync();
        await Save(popup);
        await Expect(popup.Locator("#message")).ToHaveTextAsync("Saved.");

        var id = await app.Database.Get<string>("select id from project_tasks where title = $1", title);
        Assert.Equal($"{projectId}|3|2|2031-02-03|true|0", await app.Database.Get<string>(
            "select concat_ws('|', project_id, priority, effort, due_on, is_to_do::text, cardinality(note_ids)) from project_tasks where id = $1", id!));
        await Expect(popup.Locator("#open")).ToHaveTextAsync("Open the task");
        Assert.Equal($"{app.Address}/projects/tasks/{id}", await popup.Locator("#open").GetAttributeAsync("href"));
        Assert.Equal(0L, await app.Database.Get<long>("select count(*) from notes where title = $1", title));

        // The next one is a task for the same project
        popup = await plugin.OpenPopup(website);
        await Expect(popup.Locator("input[value=task]")).ToBeCheckedAsync();
        await Expect(popup.Locator("#title")).ToBeFocusedAsync();
        await Expect(popup.Locator("#project")).ToHaveValueAsync(projectId);
    }

    [Fact]
    public async Task Save_a_page_as_a_task_with_a_note()
    {
        var title = NewName("With a note");
        await using var plugin = await Plugin.Start();
        await plugin.Connect(app, await app.AddKey(NewName("Plugin")));
        var website = await plugin.OpenWebsite(await AddWebsite(title));
        var popup = await plugin.OpenPopup(website);
        await popup.Locator("input[value=task]").CheckAsync();
        await popup.Locator("#with-note").CheckAsync();
        await popup.Locator("input[value=link]").CheckAsync();

        // Only the task fails, so the next try doesn't make another note
        await popup.EvaluateAsync("() => { window.realFetch = fetch; window.fetch = (...x) => x[0].includes('CreateTask') ? Promise.reject(new TypeError()) : realFetch(...x); }");
        await Save(popup);
        await Expect(popup.Locator("#message")).ToContainTextAsync("Is it running?");
        await popup.EvaluateAsync("() => { window.fetch = window.realFetch; }");
        await Save(popup);
        await Expect(popup.Locator("#message")).ToHaveTextAsync("Saved.");
        Assert.Equal(1L, await app.Database.Get<long>("select count(*) from notes where title = $1", title));
        Assert.Equal(await GetNoteId(title), await app.Database.Get<string>("select array_to_string(note_ids, ',') from project_tasks where title = $1", title));
    }

    [Fact]
    public async Task Without_tasks_in_an_older_app()
    {
        await using var plugin = await Plugin.Start();
        await plugin.Connect(app, await app.AddKey(NewName("Plugin")));
        var website = await plugin.OpenWebsite(await AddWebsite(NewName()));
        var popup = await plugin.OpenPopup(website, script: "const f = fetch; window.fetch = (...x) => f(...(x[0].includes('/api/Task/') ? [x[0] + 'x', x[1]] : x));");
        await Expect(popup.Locator("#save")).ToBeVisibleAsync();
        await Expect(popup.Locator("#types")).ToBeHiddenAsync();
        await Save(popup);
        await Expect(popup.Locator("#message")).ToContainTextAsync("Saved");
    }

    [Fact]
    public async Task Save_the_selected_text()
    {
        var title = NewName("Selected");
        await using var plugin = await Plugin.Start();
        await plugin.Connect(app, await app.AddKey(NewName("Plugin")));
        var website = await plugin.OpenWebsite(await AddWebsite(title));
        await website.EvaluateAsync("getSelection().setBaseAndExtent(one.firstChild, 0, two.firstChild, 6)");

        var popup = await plugin.OpenPopup(website);
        await Expect(popup.Locator("input[value=selection]")).ToBeCheckedAsync();
        await Expect(popup.Locator("#preview")).ToHaveTextAsync("First item Second");
        await Expect(popup.Locator("#images-line")).ToBeHiddenAsync();
        await Save(popup);
        await Expect(popup.Locator("#message")).ToHaveTextAsync("Saved.");

        var body = await app.GetNote<string>(await GetNoteId(title), "body");
        Assert.Matches("""</p><ul><li>First <a href="[^"]*/more\.html"[^>]*>item</a></li><li>Second</li></ul>$""", body);
    }

    [Fact]
    public async Task Save_only_the_link_and_keep_everything_after_an_error()
    {
        var title = NewName("Link");
        var keyName = NewName("Plugin");
        await using var plugin = await Plugin.Start();
        await plugin.Connect(app, await app.AddKey(keyName));
        var website = await plugin.OpenWebsite(await AddWebsite("Page of a website"));
        var popup = await plugin.OpenPopup(website, canLoadImages: false);
        await Expect(popup.Locator("#images")).ToBeDisabledAsync();
        await Expect(popup.Locator("#allow-images")).ToBeVisibleAsync();
        await popup.Locator("#title").FillAsync(title);
        await popup.Locator("input[value=link]").CheckAsync();
        await Expect(popup.Locator("#preview")).ToHaveTextAsync(website.Url);

        // The app is away for a moment
        await popup.EvaluateAsync("() => { window.realFetch = fetch; window.fetch = () => Promise.reject(new TypeError('Failed to fetch')); }");
        await Save(popup);
        await Expect(popup.Locator("#message")).ToContainTextAsync("Is it running?");
        await Expect(popup.Locator("#title")).ToHaveValueAsync(title);
        await popup.EvaluateAsync("() => { window.fetch = window.realFetch; }");
        await Save(popup);
        await Expect(popup.Locator("#message")).ToHaveTextAsync("Saved.");

        var body = await app.GetNote<string>(await GetNoteId(title), "body");
        Assert.Matches("^<p>From <a [^>]*>127\\.0\\.0\\.1:\\d+</a></p>$", body);

        // A key that was deleted
        var keyId = await app.Database.Get<string>("select id from api_keys where name = $1", keyName);
        _ = await app.Client.Post("/settings/api-keys/delete", new() { ["id"] = keyId! });
        popup = await plugin.OpenPopup(website);
        await Expect(popup.Locator("#message")).ToContainTextAsync("doesn't accept the key");
    }
}
