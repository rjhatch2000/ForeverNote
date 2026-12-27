using Npgsql;
using System.Security.Cryptography;

namespace ForeverNote.Tests.Infrastructure;

/// <summary>
/// An empty database with a name of its own, that is dropped after the tests. The database with the real notes is never opened.
/// </summary>
public sealed class TestDatabase : IAsyncDisposable
{
    private const string PREFIX = "forevernote_test_";
    private static readonly SemaphoreSlim _cleanUpLock = new(1, 1);
    private static bool _isCleanedUp;

    private readonly string _serverConnectionString;
    // Open as long as the database is in use, so another test run doesn't take it for one that was left behind
    private NpgsqlConnection _inUse = null!;

    public string ConnectionString { get; }

    private TestDatabase(string serverConnectionString)
    {
        _serverConnectionString = serverConnectionString;
        ConnectionString = new NpgsqlConnectionStringBuilder(serverConnectionString)
        {
            Database = PREFIX + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(6)),
            // A new connection for every query uses up the ports of the computer
            Pooling = true,
        }.ConnectionString;
    }

    public string Name => new NpgsqlConnectionStringBuilder(ConnectionString).Database!;

    public static async Task<TestDatabase> Create()
    {
        var database = new TestDatabase(GetServer());
        await using (var server = await Open(database._serverConnectionString))
        {
            await CleanUp(server);
            await Execute(server, $"create database {database.Name}");
        }
        database._inUse = await Open(database.ConnectionString);
        return database;
    }

    /// <summary>
    /// The server of docker-compose.yml, or the one in FOREVERNOTE_TEST_POSTGRES (a connection string)
    /// </summary>
    private static string GetServer()
    {
        var builder = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("FOREVERNOTE_TEST_POSTGRES") ?? "");
        if (string.IsNullOrEmpty(builder.Host))
        {
            var file = Path.Combine(Paths.Repository, ".env");
            var password = File.Exists(file)
                ? File.ReadLines(file).FirstOrDefault(x => x.StartsWith("POSTGRES_PASSWORD="))?.Split('=', 2)[1].Trim()
                : null;
            builder = new NpgsqlConnectionStringBuilder
            {
                Host = "127.0.0.1",
                Port = 5434,
                Username = "forevernote",
                Password = password ?? throw new InvalidOperationException("The tests need POSTGRES_PASSWORD in the .env file, see README.md."),
            };
        }
        // Always there, and without notes
        builder.Database = "postgres";
        builder.Pooling = false;
        return builder.ConnectionString;
    }

    // Databases of test runs that were stopped halfway
    private static async Task CleanUp(NpgsqlConnection server)
    {
        await _cleanUpLock.WaitAsync();
        try
        {
            if (_isCleanedUp)
                return;
            _isCleanedUp = true;

            var names = new List<string>();
            await using (var command = new NpgsqlCommand(
                "select datname from pg_database d where starts_with(datname, @prefix) and not exists (select 1 from pg_stat_activity a where a.datname = d.datname)", server))
            {
                command.Parameters.AddWithValue("prefix", PREFIX);
                await using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                    names.Add(reader.GetString(0));
            }
            foreach (var name in names)
            {
                try
                {
                    await Execute(server, $"drop database if exists {name}");
                }
                catch (PostgresException)
                {
                    // In use after all
                }
            }
        }
        finally
        {
            _ = _cleanUpLock.Release();
        }
    }

    public async Task<T?> Get<T>(string sql, params object[] parameters)
    {
        await using var connection = await Open(ConnectionString);
        await using var command = CreateCommand(connection, sql, parameters);
        var value = await command.ExecuteScalarAsync();
        return value is null or DBNull ? default : (T)value;
    }

    public async Task Execute(string sql, params object[] parameters)
    {
        await using var connection = await Open(ConnectionString);
        await using var command = CreateCommand(connection, sql, parameters);
        _ = await command.ExecuteNonQueryAsync();
    }

    // The parameters are $1, $2, ...
    private static NpgsqlCommand CreateCommand(NpgsqlConnection connection, string sql, object[] parameters)
    {
        var command = new NpgsqlCommand(sql, connection);
        foreach (var parameter in parameters)
            _ = command.Parameters.Add(new NpgsqlParameter { Value = parameter });
        return command;
    }

    private static async Task Execute(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        _ = await command.ExecuteNonQueryAsync();
    }

    private static async Task<NpgsqlConnection> Open(string connectionString)
    {
        var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        return connection;
    }

    /// <summary>Forgets the connections, because the database was replaced</summary>
    public async Task Reconnect()
    {
        NpgsqlConnection.ClearPool(new NpgsqlConnection(ConnectionString));
        await _inUse.DisposeAsync();
        _inUse = await Open(ConnectionString);
    }

    public async ValueTask DisposeAsync()
    {
        if (_inUse != null)
            await _inUse.DisposeAsync();
        NpgsqlConnection.ClearPool(new NpgsqlConnection(ConnectionString));
        await using var server = await Open(_serverConnectionString);
        await Execute(server, $"drop database if exists {Name} with (force)");
    }
}
