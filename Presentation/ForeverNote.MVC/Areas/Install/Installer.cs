using ForeverNote.Core.Data;
using ForeverNote.Core.Data.Postgres;
using ForeverNote.Core.Domain.Users;
using ForeverNote.Core.Extensions;
using ForeverNote.MVC.Areas.Install.Models;
using ForeverNote.Services.Users;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.ComponentModel.DataAnnotations;

namespace ForeverNote.MVC.Areas.Install
{
    /// <summary>
    /// Makes the tables and the first account, and then saves the connection in Settings.cfg
    /// </summary>
    public class Installer
    {
        private const int CONNECT_SECONDS = 5;

        private readonly SemaphoreSlim _lock = new(1, 1);
        private readonly ILogger<Installer> _logger;

        public Installer(ILogger<Installer> logger)
        {
            _logger = logger;
        }

        public bool IsFinished { get; private set; }

        /// <summary>
        /// The account that the database already had, or null
        /// </summary>
        public string? ExistingEmail { get; private set; }

        /// <returns>What is wrong, by the name of the field ("" for all of it). Empty when it is installed.</returns>
        public async Task<Dictionary<string, string>> Install(InstallViewModel model)
        {
            await _lock.WaitAsync();
            try
            {
                if (IsFinished)
                    return [];

                var connectionString = new NpgsqlConnectionStringBuilder
                {
                    Host = model.Host!.Trim(),
                    Port = model.Port!.Value,
                    Database = model.Database!.Trim(),
                    Username = model.DatabaseUser!.Trim(),
                    Password = model.DatabasePassword,
                }.ConnectionString;

                var state = await GetState(connectionString);
                if (state == DatabaseState.Other)
                    return Error(nameof(model.Database), "This database is used by another program, or by a newer version of ForeverNote. Choose another name.");

                if (state != DatabaseState.HasAccount)
                {
                    var errors = CheckAccount(model);
                    if (errors.Count > 0)
                        return errors;
                }

                await using (var context = new ForeverNoteDbContext(new DbContextOptionsBuilder<ForeverNoteDbContext>().UseNpgsql(connectionString).Options))
                {
                    // Also makes the database when it is missing
                    await context.Database.MigrateAsync();
                    ExistingEmail = await context.Set<User>().OrderBy(x => x.CreatedOnUtc).Select(x => x.Email).FirstOrDefaultAsync();
                    if (ExistingEmail == null)
                    {
                        _ = context.Add(FirstUser.Create(model.Email!, model.Password!));
                        _ = await context.SaveChangesAsync();
                    }
                }

                // Last: with this file the real app starts
                _ = Directory.CreateDirectory(Path.GetDirectoryName(CommonPath.SettingsPath)!);
                await DataSettingsManager.SaveSettings(new DataSettings { ConnectionString = connectionString, DbProvider = DbProvider.PostgreSQL });
                IsFinished = true;
                return [];
            }
            catch (PostgresException exception) when (exception.SqlState is PostgresErrorCodes.InvalidPassword or PostgresErrorCodes.InvalidAuthorizationSpecification)
            {
                return Error(nameof(model.DatabasePassword), "The database doesn't accept this username and password.");
            }
            catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.InsufficientPrivilege)
            {
                return Error(nameof(model.DatabaseUser), $"This user may not do that in the database: {exception.MessageText}");
            }
            catch (PostgresException exception)
            {
                _logger.LogError(exception, "Could not install");
                return Error("", $"The database reported an error: {exception.MessageText}");
            }
            catch (Exception exception) when (exception is NpgsqlException or System.Net.Sockets.SocketException or TimeoutException)
            {
                _logger.LogWarning(exception, "Could not connect to the database");
                return Error(nameof(model.Host), "The database can't be reached. Are the server and the port right, and is it running? For the one of docker-compose.yml, Docker has to be running.");
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return Error("", $"The app can't write its settings. {exception.Message}");
            }
            catch (ArgumentException exception)
            {
                return Error("", $"This isn't a connection that the app can use. {exception.Message}");
            }
            finally
            {
                _ = _lock.Release();
            }
        }

        private static Dictionary<string, string> Error(string field, string message) => new() { [field] = message };

        private static Dictionary<string, string> CheckAccount(InstallViewModel model)
        {
            var minLength = new UserSettings().PasswordMinLength;
            var errors = new Dictionary<string, string>();
            if (string.IsNullOrWhiteSpace(model.Email) || !new EmailAddressAttribute().IsValid(model.Email.Trim()))
                errors[nameof(model.Email)] = "Enter an email address.";
            if ((model.Password ?? "").Length < minLength)
                errors[nameof(model.Password)] = $"Use at least {minLength} characters.";
            else if (model.Password != model.ConfirmPassword)
                errors[nameof(model.ConfirmPassword)] = "The passwords are not the same.";
            return errors;
        }

        private enum DatabaseState
        {
            Missing,
            Empty,
            HasAccount,
            Other,
        }

        // Only looks, so nothing changes in a database that turns out to be the wrong one
        private static async Task<DatabaseState> GetState(string connectionString)
        {
            await using var connection = CreateConnection(connectionString);
            try
            {
                await connection.OpenAsync();
            }
            catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.InvalidCatalogName)
            {
                return DatabaseState.Missing;
            }

            if (!await Get("""select to_regclass('public."__EFMigrationsHistory"') is not null"""))
            {
                return await Get("select exists (select 1 from information_schema.tables where table_schema not in ('pg_catalog', 'information_schema'))")
                    ? DatabaseState.Other
                    : DatabaseState.Empty;
            }

            await using (var context = new ForeverNoteDbContext(new DbContextOptionsBuilder<ForeverNoteDbContext>().UseNpgsql(connectionString).Options))
            {
                if ((await context.Database.GetAppliedMigrationsAsync()).Except(context.Database.GetMigrations()).Any())
                    return DatabaseState.Other;
            }

            return await Get("select to_regclass('public.users') is not null") && await Get("select exists (select 1 from users)")
                ? DatabaseState.HasAccount
                : DatabaseState.Empty;

            async Task<bool> Get(string sql)
            {
                await using var command = new NpgsqlCommand(sql, connection);
                return (bool)(await command.ExecuteScalarAsync())!;
            }
        }

        private static NpgsqlConnection CreateConnection(string connectionString)
        {
            return new(new NpgsqlConnectionStringBuilder(connectionString) { Timeout = CONNECT_SECONDS, Pooling = false }.ConnectionString);
        }
    }
}
