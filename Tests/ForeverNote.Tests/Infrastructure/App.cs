using ForeverNote.Tests.Infrastructure;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

[assembly: AssemblyFixture(typeof(App))]
[assembly: AssemblyFixture(typeof(ForeverNote.Tests.Infrastructure.Browser))]

namespace ForeverNote.Tests.Infrastructure;

/// <summary>
/// The real app, started as a program of its own with a temporary folder and an empty database. It never sees the
/// Settings.cfg of the real app, so it can't reach the real notes.
/// Most tests share one, so they use names of their own. A test class that changes something for the whole app
/// (like the password or the settings) gets its own with IClassFixture&lt;OwnApp&gt;.
/// </summary>
public class App : IAsyncLifetime
{
    public const string EMAIL = "admin@forevernote.com";
    public const string PASSWORD = "a-password-for-tests";

    private static readonly string _folders = Path.Combine(Path.GetTempPath(), "ForeverNote.Tests");

    private readonly StringBuilder _output = new();
    private TaskCompletionSource<string> _address = null!;
    private Process? _process;

    public TestDatabase Database { get; private set; } = null!;
    public string Address { get; private set; } = null!;
    public string Folder { get; } = Path.Combine(_folders, Path.GetRandomFileName());
    /// <summary>Signed in</summary>
    public Client Client { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        try
        {
            Database = await TestDatabase.Create();
            await PrepareDatabase();
            CreateFolder();
            await Start();
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    /// <summary>Whether the scheduler runs. The first thing it does is a backup.</summary>
    protected virtual bool RunsTasks => false;

    /// <summary>Whether the app knows its database. If not, it starts with the install page.</summary>
    protected virtual bool IsInstalled => true;

    /// <summary>The container that the app makes its backups in</summary>
    protected virtual string BackupContainer => "forevernote-postgres";

    /// <summary>What is in the database before the app starts for the first time</summary>
    protected virtual Task PrepareDatabase() => Task.CompletedTask;

    public Client CreateClient() => new(Address);

    public async Task<Client> SignIn()
    {
        var client = CreateClient();
        Assert.True(await client.SignIn(EMAIL, PASSWORD), "Can't sign in.");
        return client;
    }

    // Only what the app needs. Never the whole App_Data: it has the real connection string and the backups.
    private void CreateFolder()
    {
        // Of test runs that were stopped halfway
        foreach (var old in new DirectoryInfo(_folders) is { Exists: true } folders ? folders.GetDirectories() : [])
        {
            if (old.CreationTimeUtc < DateTime.UtcNow.AddDays(-1))
                Delete(old.FullName);
        }

        var appData = Directory.CreateDirectory(Path.Combine(Folder, "App_Data")).FullName;
        File.Copy(Path.Combine(Paths.App, "App_Data", "appsettings.json"), Path.Combine(appData, "appsettings.json"));
        foreach (var file in Directory.GetFiles(Paths.App, "appsettings*.json"))
            File.Copy(file, Path.Combine(Folder, Path.GetFileName(file)));
        var web = Path.Combine(Paths.App, "wwwroot");
        foreach (var folder in Directory.GetDirectories(web, "*", SearchOption.AllDirectories).Prepend(web))
        {
            var copy = Directory.CreateDirectory(Path.Combine(Folder, Path.GetRelativePath(Paths.App, folder))).FullName;
            foreach (var file in Directory.GetFiles(folder))
                File.Copy(file, Path.Combine(copy, Path.GetFileName(file)));
        }
        if (IsInstalled)
            File.WriteAllText(Path.Combine(appData, "Settings.cfg"), JsonSerializer.Serialize(new { Database.ConnectionString }));
    }

    /// <summary>Starts the app, and signs in. After a stop it has another address.</summary>
    public async Task Start()
    {
        _address = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var address = _address;
        var start = new ProcessStartInfo("dotnet", [Paths.AppProgram, "--contentRoot", Folder, "--urls", $"http://127.0.0.1:{(IsInstalled ? 0 : GetFreePort())}"])
        {
            WorkingDirectory = Folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        start.Environment["Admin__Email"] = EMAIL;
        start.Environment["Admin__Password"] = PASSWORD;
        start.Environment["Application__DisableHostedService"] = RunsTasks ? "false" : "true";
        start.Environment["Backup__Container"] = BackupContainer;
        start.Environment["Alerts__EmailAfterSeconds"] = "4";

        _process = new Process { StartInfo = start, EnableRaisingEvents = true };
        _process.OutputDataReceived += (_, e) => Read(e.Data);
        _process.ErrorDataReceived += (_, e) => Read(e.Data);
        _process.Exited += (_, _) => address.TrySetException(new InvalidOperationException("The app stopped."));
        _ = _process.Start();
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
        try
        {
            Address = await address.Task.WaitAsync(TimeSpan.FromMinutes(1));
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException($"The app didn't start. It wrote:\n{Output}", exception);
        }
        Client = IsInstalled ? await SignIn() : CreateClient();
    }

    // The install page and the app after it have the same address, so that can't be left to the app
    private static int GetFreePort()
    {
        using var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        return ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
    }

    private void Read(string? line)
    {
        if (line == null)
            return;
        lock (_output)
            _ = _output.AppendLine(line);
        var match = Regex.Match(line, @"Now listening on: (http://\S+)");
        if (match.Success)
            _ = _address.TrySetResult(match.Groups[1].Value);
    }

    /// <summary>What the app wrote to the console</summary>
    public string Output
    {
        get
        {
            lock (_output)
                return _output.ToString();
        }
    }

    public async Task Stop()
    {
        Client?.Dispose();
        if (_process == null)
            return;

        try
        {
            _process.Kill(entireProcessTree: true);
            await _process.WaitForExitAsync();
        }
        catch (InvalidOperationException)
        {
            // It never started
        }
        _process.Dispose();
        _process = null;
    }

    public async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        await Stop();
        Delete(Folder);
        if (Database != null)
            await Database.DisposeAsync();
    }

    // What can't be deleted now is deleted by a later test run
    private static void Delete(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}

/// <summary>
/// An app that only the tests of one class use
/// </summary>
public sealed class OwnApp : App;

/// <summary>
/// An app that only the tests of one class use, with the scheduler
/// </summary>
public sealed class OwnAppWithTasks : App
{
    protected override bool RunsTasks => true;
}

/// <summary>
/// An app that lets alerts go off without a page, and emails them
/// </summary>
public sealed class OwnAppWithAlerts : App
{
    protected override bool RunsTasks => true;
}

/// <summary>
/// An app of which the backups fail
/// </summary>
public sealed class OwnAppWithBrokenBackups : App
{
    protected override bool RunsTasks => true;
    protected override string BackupContainer => "forevernote-no-such-container";
}

/// <summary>
/// An app that starts with the install page. Every test needs a new one.
/// </summary>
public sealed class NewApp : App
{
    protected override bool IsInstalled => false;

    public static async Task<NewApp> Create()
    {
        var app = new NewApp();
        await app.InitializeAsync();
        return app;
    }
}
