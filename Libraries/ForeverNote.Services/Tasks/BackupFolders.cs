using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Common;
using ForeverNote.Core.Extensions;
using ForeverNote.Services.Configuration;
using System;
using System.Collections.Generic;
using System.Data.Common;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ForeverNote.Services.Tasks
{
    /// <summary>
    /// The folder with the backups, and a second one, for example on another drive, that gets a copy of them
    /// </summary>
    public class BackupFolders
    {
        private const int KEEP = 30;
        private const string PARTIAL = ".partial";

        private static readonly SemaphoreSlim _copyLock = new(1, 1);

        private readonly ISettingService _settingService;

        public BackupFolders(ISettingService settingService)
        {
            _settingService = settingService;
        }

        /// <summary>
        /// Outside of wwwroot, so nobody can download them
        /// </summary>
        public static string MainFolder => Path.Combine(CommonPath.BaseDirectory, CommonPath.AppData, CommonPath.Param, "Backups");

        /// <summary>
        /// Null when there is none
        /// </summary>
        public string SecondFolder => _settingService.LoadSetting<BackupSettings>().SecondFolder;

        /// <summary>
        /// Whether both folders are lost when one drive breaks
        /// </summary>
        public bool IsOnSameDrive => SecondFolder != null &&
            string.Equals(Path.GetPathRoot(SecondFolder), Path.GetPathRoot(Path.GetFullPath(MainFolder)), StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Changes the second folder, and makes it if it doesn't exist. Empty for none; the copies in the old one stay.
        /// </summary>
        /// <returns>What is wrong with the folder, or null when it is saved</returns>
        public async Task<string> SetSecondFolder(string folder)
        {
            // Copy as path in Windows puts quotes around it
            folder = folder?.Trim().Trim('"').Trim();
            if (string.IsNullOrEmpty(folder))
            {
                await _settingService.SaveSetting(new BackupSettings());
                return null;
            }

            if (!Path.IsPathFullyQualified(folder))
                return "Enter the whole path of the folder, including the drive.";

            try
            {
                folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
                if (IsInside(folder, CommonPath.BaseDirectory))
                    return "Choose a folder outside of the app.";

                _ = Directory.CreateDirectory(folder);
                var testFile = Path.Combine(folder, $"ForeverNote-{Guid.NewGuid()}.tmp");
                await using (new FileStream(testFile, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.DeleteOnClose))
                {
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                return $"The app can't write in this folder. {exception.Message}";
            }

            await _settingService.SaveSetting(new BackupSettings { SecondFolder = folder });
            return null;
        }

        private static bool IsInside(string folder, string parent)
        {
            var path = Path.GetRelativePath(parent, folder);
            return path == "." || !Path.IsPathRooted(path) && path != ".." && !path.StartsWith(".." + Path.DirectorySeparatorChar);
        }

        /// <summary>
        /// Copies the backups that the second folder doesn't have yet, and keeps the newest 30 there
        /// </summary>
        public async Task CopyToSecondFolder()
        {
            await _copyLock.WaitAsync();
            try
            {
                var folder = SecondFolder;
                if (folder == null)
                    return;

                // Not made here: another drive can have the letter now
                if (!Directory.Exists(folder))
                    throw new DirectoryNotFoundException($"The second backup folder {folder} can't be found. Is its drive connected?");

                // Left behind when the app stopped halfway
                foreach (var file in GetBackups(folder, PARTIAL))
                    file.Delete();

                var copies = GetBackups(folder).ToDictionary(x => x.Name, x => x.Length);
                // The newest first, that is the one that matters most
                foreach (var backup in GetBackups(MainFolder).Take(KEEP))
                {
                    if (!copies.TryGetValue(backup.Name, out var length) || length != backup.Length)
                        await Copy(backup.FullName, Path.Combine(folder, backup.Name));
                }

                DeleteOld(folder);
            }
            finally
            {
                _ = _copyLock.Release();
            }
        }

        private static async Task Copy(string file, string copy)
        {
            var partialCopy = copy + PARTIAL;
            try
            {
                await using (var input = File.OpenRead(file))
                await using (var output = new FileStream(partialCopy, FileMode.CreateNew))
                {
                    await input.CopyToAsync(output);
                    // Really on the drive, not only in the memory of the computer
                    output.Flush(flushToDisk: true);
                }

                if (await GetHash(file) != await GetHash(partialCopy))
                    throw new IOException($"The copy of {Path.GetFileName(file)} in the second backup folder is not the same as the backup.");

                File.Move(partialCopy, copy, overwrite: true);
            }
            catch
            {
                try
                {
                    File.Delete(partialCopy);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // The drive is gone. The next time deletes it; the first error tells more.
                }
                throw;
            }
        }

        private static async Task<string> GetHash(string file)
        {
            await using var stream = File.OpenRead(file);
            return Convert.ToHexString(await SHA256.HashDataAsync(stream));
        }

        /// <summary>
        /// Deletes all but the newest 30 backups of this database
        /// </summary>
        public static void DeleteOld(string folder)
        {
            foreach (var oldBackup in GetBackups(folder).Skip(KEEP))
                oldBackup.Delete();
        }

        // Only backups of this database, the newest first
        private static List<FileInfo> GetBackups(string folder, string extension = "")
        {
            var directory = new DirectoryInfo(folder);
            if (!directory.Exists)
                return [];

            var connection = new DbConnectionStringBuilder { ConnectionString = DataSettingsManager.LoadSettings().ConnectionString };
            var name = new Regex($@"^{Regex.Escape((string)connection["Database"])}_\d{{4}}-\d{{2}}-\d{{2}}_\d{{6}}\.dump{Regex.Escape(extension)}$");
            return directory.GetFiles()
                .Where(x => name.IsMatch(x.Name))
                .OrderByDescending(x => x.Name, StringComparer.Ordinal)
                .ToList();
        }
    }
}
