using Microsoft.Playwright;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ForeverNote.Tests.Infrastructure;

/// <summary>
/// Microsoft Edge without a window, with the browser plugin. The plugin is opened in a tab instead of behind its button,
/// which Playwright can't click.
/// </summary>
public sealed class Plugin : IAsyncDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ForeverNote.Tests", Path.GetRandomFileName());
    private readonly List<string> _errors = [];
    private IPlaywright _playwright = null!;
    private IBrowserContext _context = null!;
    private string _address = null!;

    public static async Task<Plugin> Start()
    {
        var plugin = new Plugin();
        try
        {
            var path = Path.Combine(Paths.Repository, "Presentation", "ForeverNote.BrowserPlugin", "plugin");
            plugin._address = $"chrome-extension://{GetId(path)}/";
            plugin._playwright = await Playwright.CreateAsync();
            plugin._context = await plugin._playwright.Chromium.LaunchPersistentContextAsync(plugin._folder, new()
            {
                Channel = "msedge",
                Headless = true,
                IgnoreDefaultArgs = ["--disable-extensions"],
                Args = [$"--disable-extensions-except={path}", $"--load-extension={path}"],
            });
            plugin._context.SetDefaultTimeout(10_000);
            return plugin;
        }
        catch
        {
            await plugin.DisposeAsync();
            throw;
        }
    }

    // How the browser makes the id of an extension in a folder
    private static string GetId(string path)
    {
        var hash = SHA256.HashData(Encoding.Unicode.GetBytes(char.ToUpperInvariant(path[0]) + path[1..]));
        return string.Concat(Convert.ToHexStringLower(hash)[..32].Select(x => (char)('a' + Convert.ToInt32(x.ToString(), 16))));
    }

    /// <summary>
    /// Runs a script in the part of the plugin that has no page, without waiting for it. Playwright can't do that itself.
    /// The browser starts that part when something happens in the plugin.
    /// </summary>
    public async Task RunInBackground(string script)
    {
        var session = await _context.Browser!.NewBrowserCDPSessionAsync();
        var targets = await session.SendAsync("Target.getTargets");
        var id = targets!.Value.GetProperty("targetInfos").EnumerateArray()
            .Single(x => x.GetProperty("type").GetString() == "service_worker" && x.GetProperty("url").GetString()!.StartsWith(_address))
            .GetProperty("targetId").GetString()!;
        var target = await session.SendAsync("Target.attachToTarget", new() { ["targetId"] = id, ["flatten"] = false });
        _ = await session.SendAsync("Target.sendMessageToTarget", new()
        {
            ["sessionId"] = target!.Value.GetProperty("sessionId").GetString()!,
            ["message"] = JsonSerializer.Serialize(new { id = 1, method = "Runtime.evaluate", @params = new { expression = script } }),
        });
    }

    public IReadOnlyList<IPage> Pages => _context.Pages;

    public async Task<IPage> OpenWebsite(string url)
    {
        var page = await _context.NewPageAsync();
        _ = await page.GotoAsync(url);
        return page;
    }

    public async Task<IPage> OpenOptions()
    {
        var page = await Open("options.html", "");
        // The page fills in what it knows first
        await Assertions.Expect(page.Locator("#address")).Not.ToHaveValueAsync("");
        return page;
    }

    /// <summary>Opens what the button of the plugin shows</summary>
    /// <param name="website">The tab that it is for</param>
    /// <param name="canLoadImages">The answer to the question of the browser, which Playwright can't click either</param>
    /// <param name="script">Runs before those of the plugin</param>
    public Task<IPage> OpenPopup(IPage website, bool canLoadImages = true, string script = "") => Open("popup.html", script + $$"""

        const query = chrome.tabs.query.bind(chrome.tabs);
        chrome.tabs.query = async () => (await query({})).filter(x => x.url === '{{website.Url}}');
        const contains = chrome.permissions.contains.bind(chrome.permissions);
        chrome.permissions.contains = async x => x.origins.includes('https://*/*') ? {{(canLoadImages ? "true" : "false")}} : contains(x);
        """);

    private async Task<IPage> Open(string file, string script)
    {
        var page = await _context.NewPageAsync();
        page.PageError += (_, error) => _errors.Add(error);
        await page.AddInitScriptAsync(script);
        _ = await page.GotoAsync(_address + file);
        return page;
    }

    public async Task Connect(App app, string key)
    {
        var options = await OpenOptions();
        await options.Locator("#address").FillAsync(app.Address);
        await options.Locator("#key").FillAsync(key);
        await options.Locator("button[type=submit]").ClickAsync();
        await Assertions.Expect(options.Locator("#message")).ToContainTextAsync("Connected");
        await options.CloseAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_context != null)
            await _context.CloseAsync();
        _playwright?.Dispose();
        try
        {
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A later test run deletes it
        }
        Assert.Empty(_errors);
    }
}
