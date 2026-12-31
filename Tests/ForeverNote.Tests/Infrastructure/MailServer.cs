using MimeKit;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ForeverNote.Tests.Infrastructure;

/// <summary>
/// A mail server that keeps the emails, so no test ever sends a real one
/// </summary>
public sealed class MailServer : IDisposable
{
    public const string USER = "someone";
    public const string PASSWORD = "a-Secret-of-the-server";

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);

    public ConcurrentQueue<MimeMessage> Messages { get; } = [];
    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;
    public bool RefusesAddress { get; set; }
    public int Tries;

    public MailServer()
    {
        _listener.Start();
        _ = Listen();
    }

    /// <summary>Waits until there are so many: the app sends them after it answered</summary>
    public Task WaitForMessages(int count) => AppExtensions.WaitFor(() => Task.FromResult(Messages.Count >= count), seconds: 20);

    /// <summary>What the Settings page sends</summary>
    public Dictionary<string, string> GetSettings(string password = PASSWORD) => new()
    {
        ["To"] = "me@example.com", ["Host"] = "127.0.0.1", ["Port"] = $"{Port}", ["Security"] = "2", ["UserName"] = USER, ["password"] = password, ["From"] = "app@example.com",
    };

    private async Task Listen()
    {
        try
        {
            while (true)
                _ = Answer(await _listener.AcceptTcpClientAsync());
        }
        catch (Exception exception) when (exception is SocketException or ObjectDisposedException)
        {
        }
    }

    private async Task Answer(TcpClient client)
    {
        using var connection = client;
        using var stream = connection.GetStream();
        using var reader = new StreamReader(stream, Encoding.Latin1);
        using var writer = new StreamWriter(stream, Encoding.Latin1) { NewLine = "\r\n", AutoFlush = true };
        var isSignedIn = false;
        try
        {
            await writer.WriteLineAsync("220 test");
            while (await reader.ReadLineAsync() is { } line)
            {
                var command = line.Split(' ')[0].ToUpperInvariant();
                switch (command)
                {
                    case "EHLO":
                        await writer.WriteLineAsync("250-test");
                        await writer.WriteLineAsync("250 AUTH PLAIN");
                        break;
                    case "AUTH":
                        isSignedIn = Encoding.UTF8.GetString(Convert.FromBase64String(line.Split(' ')[2])) == $"\0{USER}\0{PASSWORD}";
                        await writer.WriteLineAsync(isSignedIn ? "235 ok" : "535 wrong");
                        break;
                    case "RCPT":
                        _ = Interlocked.Increment(ref Tries);
                        await writer.WriteLineAsync(RefusesAddress ? "550 no such person" : "250 ok");
                        break;
                    case "DATA":
                        await writer.WriteLineAsync(isSignedIn ? "354 go on" : "530 sign in first");
                        if (!isSignedIn)
                            break;
                        var text = new StringBuilder();
                        while (await reader.ReadLineAsync() is { } part && part != ".")
                            _ = text.Append(part.StartsWith("..") ? part[1..] : part).Append("\r\n");
                        using (var content = new MemoryStream(Encoding.Latin1.GetBytes(text.ToString())))
                            Messages.Enqueue(await MimeMessage.LoadAsync(content));
                        await writer.WriteLineAsync("250 ok");
                        break;
                    case "QUIT":
                        await writer.WriteLineAsync("221 bye");
                        return;
                    default:
                        await writer.WriteLineAsync("250 ok");
                        break;
                }
            }
        }
        catch (IOException)
        {
        }
    }

    public void Dispose() => _listener.Dispose();
}
