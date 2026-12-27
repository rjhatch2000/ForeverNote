using ForeverNote.Core.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;
using System.Data.Common;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace ForeverNote.Services.Tasks
{
    /// <summary>
    /// Saves the whole database to a dated file in App_Data/Backups, and keeps the newest 30. The second folder, if there is one, gets a copy.
    /// Does the same as scripts/Backup-Database.ps1; scripts/Restore-Database.ps1 restores the files.
    /// </summary>
    public class BackupDatabaseScheduleTask : IScheduleTask
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(30);

        private readonly string _container;
        private readonly BackupFolders _backupFolders;
        private readonly ContentStore _contentStore;
        private readonly ILogger<BackupDatabaseScheduleTask> _logger;

        public BackupDatabaseScheduleTask(IConfiguration configuration, BackupFolders backupFolders, ContentStore contentStore, ILogger<BackupDatabaseScheduleTask> logger)
        {
            _backupFolders = backupFolders;
            _contentStore = contentStore;
            _logger = logger;
            _container = configuration["Backup:Container"] ?? "forevernote-postgres";
        }

        public async Task Execute()
        {
            var connection = new DbConnectionStringBuilder { ConnectionString = DataSettingsManager.LoadSettings().ConnectionString };
            var database = (string)connection["Database"];
            var userName = (string)connection["Username"];

            var folder = BackupFolders.MainFolder;
            _ = Directory.CreateDirectory(folder);
            var file = Path.Combine(folder, $"{database}_{DateTime.Now:yyyy-MM-dd_HHmmss}.dump");
            var partialFile = file + ".partial";

            using var timeout = new CancellationTokenSource(Timeout);
            try
            {
                await using (var output = new FileStream(partialFile, FileMode.CreateNew))
                    await RunDocker(null, output, timeout.Token, "exec", _container, "pg_dump", "-U", userName, "-d", database, "--format=custom");

                // Reads all of the data in the file, so a damaged backup is noticed now and not when it is needed
                await using (var input = File.OpenRead(partialFile))
                    await RunDocker(input, Stream.Null, timeout.Token, "exec", "-i", _container, "pg_restore", "--file=/dev/null");

                File.Move(partialFile, file);
            }
            finally
            {
                File.Delete(partialFile);
            }

            BackupFolders.DeleteOld(folder);

            try
            {
                await _contentStore.Tidy(BackupFolders.GetOldestBackupTimeUtc(folder));
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Could not clean up the files of the notes");
            }

            try
            {
                await _backupFolders.CopyToSecondFolder();
            }
            catch (Exception exception)
            {
                // The backup itself is fine. CopyBackupsScheduleTask tries again within the hour, and shows what is wrong.
                _logger.LogWarning(exception, "Could not copy the backup to the second folder");
            }
        }

        /// <summary>
        /// pg_dump comes with the database in its container, so it always has the right version
        /// </summary>
        private static async Task RunDocker(Stream input, Stream output, CancellationToken cancellationToken, params string[] arguments)
        {
            var startInfo = new ProcessStartInfo("docker", arguments)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using var process = Process.Start(startInfo);
            try
            {
                var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
                var outputTask = process.StandardOutput.BaseStream.CopyToAsync(output, cancellationToken);
                try
                {
                    if (input != null)
                        await input.CopyToAsync(process.StandardInput.BaseStream, cancellationToken);
                    process.StandardInput.Close();
                }
                catch (IOException)
                {
                    // It stopped before reading everything; the exit code and the error tell why
                }

                await outputTask;
                var error = await errorTask;
                await process.WaitForExitAsync(cancellationToken);
                if (process.ExitCode != 0)
                    throw new InvalidOperationException($"docker {string.Join(' ', arguments)} failed: {error.Trim()}");
            }
            catch when (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                throw;
            }
        }
    }
}
