using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ForeverNote.Tests.Infrastructure;

/// <summary>
/// The installed Firefox without a window and with a profile of its own, for the browser plugin. Playwright can't load
/// that in Firefox. This talks to the remote control that is part of Firefox ("Marionette"). It can also use the
/// buttons and the questions of the browser itself.
/// </summary>
public sealed class Firefox : IAsyncDisposable
{
    private const string PLUGIN_ID = "plugin@forevernote.local";
    // Firefox chooses another one for every profile, unless it is in the settings
    private const string PLUGIN_ADDRESS = "11111111-2222-4333-8444-555555555555";

    private readonly string _profile = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ForeverNote.Tests", Path.GetRandomFileName())).FullName;
    private Process? _process;
    // Another one when Firefox had an update waiting: then it installs that and starts again
    private Process? _connectedProcess;
    private TcpClient? _connection;
    private int _lastId;

    public static async Task<Firefox> Start(string program)
    {
        var firefox = new Firefox();
        try
        {
            await firefox.Connect(program);
            return firefox;
        }
        catch
        {
            await firefox.DisposeAsync();
            throw;
        }
    }

    private async Task Connect(string program)
    {
        await File.WriteAllLinesAsync(Path.Combine(_profile, "user.js"),
        [
            // Any free one
            """user_pref("marionette.port", 0);""",
            $$"""user_pref("extensions.webextensions.uuids", "{\"{{PLUGIN_ID}}\":\"{{PLUGIN_ADDRESS}}\"}");""",
            // Its questions can be answered at once
            """user_pref("security.notification_enable_delay", 0);""",
            """user_pref("browser.shell.checkDefaultBrowser", false);""",
            """user_pref("browser.aboutwelcome.enabled", false);""",
            """user_pref("datareporting.policy.dataSubmissionEnabled", false);""",
        ]);
        var start = new ProcessStartInfo(program, ["-marionette", "-headless", "-no-remote", "-profile", _profile]) { UseShellExecute = false };
        // For the buttons of the browser itself
        start.Environment["MOZ_REMOTE_ALLOW_SYSTEM_ACCESS"] = "1";
        _process = Process.Start(start);

        var portFile = Path.Combine(_profile, "MarionetteActivePort");
        var port = 0;
        await AppExtensions.WaitFor(async () =>
        {
            try
            {
                return File.Exists(portFile) && int.TryParse(await File.ReadAllTextAsync(portFile), out port);
            }
            catch (IOException)
            {
                return false;
            }
        }, 30);
        _connection = new TcpClient();
        await _connection.ConnectAsync(IPAddress.Loopback, port);
        _ = await Read();
        var session = await Send("WebDriver:NewSession", new { });
        _connectedProcess = Process.GetProcessById(session!["capabilities"]!["moz:processID"]!.GetValue<int>());
    }

    // A message is its length, a colon and JSON
    private async Task<JsonNode> Read()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(40));
        var stream = _connection!.GetStream();
        var length = 0;
        var one = new byte[1];
        while (true)
        {
            await stream.ReadExactlyAsync(one, timeout.Token);
            if (one[0] == ':')
                break;
            length = length * 10 + one[0] - '0';
        }
        var message = new byte[length];
        await stream.ReadExactlyAsync(message, timeout.Token);
        return JsonNode.Parse(message)!;
    }

    private async Task<JsonNode?> Send(string command, object parameters)
    {
        var message = JsonSerializer.SerializeToUtf8Bytes(new[] { 0, ++_lastId, command, parameters });
        await _connection!.GetStream().WriteAsync((byte[])[.. Encoding.ASCII.GetBytes($"{message.Length}:"), .. message]);
        var answer = await Read();
        Assert.True(answer[2] == null, $"{command}: {answer[2]}");
        return answer[3];
    }

    private async Task<string?> Run(string context, string script, object?[] arguments)
    {
        _ = await Send("Marionette:SetContext", new { value = context });
        var answer = await Send("WebDriver:ExecuteAsyncScript", new
        {
            script = $$"""
                const args = [...arguments];
                const done = args.pop();
                (async () => { {{script}} })().then(x => done({ value: x == null ? null : String(x) }), x => done({ error: String(x) }));
                """,
            args = arguments,
            newSandbox = true,
        });
        _ = await Send("Marionette:SetContext", new { value = "content" });
        var result = answer!["value"]!;
        Assert.True(result["error"] == null, $"{script}: {result["error"]}");
        return result["value"]?.GetValue<string>();
    }

    /// <summary>Runs a script in the page. With return it gives a text.</summary>
    public Task<string?> RunInPage(string script, params object?[] arguments) => Run("content", script, arguments);

    private Task<string?> RunInBrowser(string script, params object?[] arguments) => Run("chrome", script, arguments);

    public Task Open(string url) => Send("WebDriver:Navigate", new { url });

    public Task OpenOptions() => Open($"moz-extension://{PLUGIN_ADDRESS}/options.html");

    /// <summary>A click like the one of a mouse: some things aren't allowed after one of a script</summary>
    public async Task Click(string selector)
    {
        var element = await Send("WebDriver:FindElement", new { @using = "css selector", value = selector });
        _ = await Send("WebDriver:ElementClick", new { id = element!["value"]!.AsObject().First().Value!.GetValue<string>() });
    }

    public Task Install(string file) => Send("Addon:Install", new { path = file, temporary = true });

    /// <summary>What the user can do on the page of the plugin in the settings of Firefox</summary>
    public Task RemovePermissions() => RunInBrowser("""
        const { ExtensionPermissions } = ChromeUtils.importESModule('resource://gre/modules/ExtensionPermissions.sys.mjs');
        const { extension } = WebExtensionPolicy.getByID(args[0]);
        const origins = extension.allowedOrigins.patterns.map(x => x.pattern).filter(x => x.startsWith('http'));
        await ExtensionPermissions.remove(extension.id, { origins, permissions: [], data_collection: [] }, extension);
        """, PLUGIN_ID);

    /// <summary>Answers Allow when the browser asks whether the plugin gets a permission</summary>
    public Task Allow() => AppExtensions.WaitFor(async () => await RunInBrowser("""
        const question = document.getElementById('addon-webext-permissions-notification');
        if (PopupNotifications.panel.state !== 'open' || !question || question.hidden)
            return 'no';
        question.button.click();
        return 'yes';
        """) == "yes", 10);

    /// <summary>Clicks the button of the plugin in the toolbar</summary>
    public Task OpenPopup() => RunInBrowser("""
        const { ExtensionParent } = ChromeUtils.importESModule('resource://gre/modules/ExtensionParent.sys.mjs');
        const { extension } = WebExtensionPolicy.getByID(args[0]);
        await ExtensionParent.apiManager.global.browserActionFor(extension).openPopup(window, false);
        """, PLUGIN_ID);

    /// <summary>Runs a script in what the button of the plugin shows, where it can use document</summary>
    public Task<string?> RunInPopup(string script) => RunInBrowser("""
        const popup = [...document.querySelectorAll('browser')].find(x => x.currentURI?.spec.endsWith('/popup.html'));
        if (!popup)
            return null;
        const name = 'forevernote-' + Math.random();
        return await new Promise(resolve => {
            popup.messageManager.addMessageListener(name, x => resolve(x.data));
            setTimeout(() => resolve(null), 2000);
            popup.messageManager.loadFrameScript('data:,' + encodeURIComponent(
                `sendAsyncMessage('${name}', (document => { ${args[0]} })(content.document))`), false);
        });
        """, script);

    /// <summary>Waits for the text of an element in what the button of the plugin shows</summary>
    public async Task ExpectInPopup(string selector, string text)
    {
        string? actual = null;
        for (var i = 0; i < 100; i++)
        {
            actual = await RunInPopup($"return document.querySelector('{selector}')?.textContent");
            if (actual?.Contains(text) == true)
                return;
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
        Assert.Fail($"{selector} is '{actual}' instead of '{text}'");
    }

    /// <summary>Waits for the text of an element in the page</summary>
    public async Task ExpectInPage(string selector, string text)
    {
        string? actual = null;
        for (var i = 0; i < 100; i++)
        {
            actual = await RunInPage("return document.querySelector(args[0])?.textContent", selector);
            if (actual?.Contains(text) == true)
                return;
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
        Assert.Fail($"{selector} is '{actual}' instead of '{text}'");
    }

    public async ValueTask DisposeAsync()
    {
        _connection?.Dispose();
        // Only the ones of this test
        foreach (var process in new[] { _process, _connectedProcess }.OfType<Process>())
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            process.Dispose();
        }
        for (var i = 0; i < 10 && Directory.Exists(_profile); i++)
        {
            try
            {
                Directory.Delete(_profile, recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // It just stopped. After a second, a later test run deletes it.
                await Task.Delay(100);
            }
        }
    }
}
