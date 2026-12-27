using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Common;
using ForeverNote.Core.Extensions;
using ForeverNote.Services.Configuration;
using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Globalization;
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

        private readonly ContentStore _contentStore;
        private readonly ISettingService _settingService;

        public BackupFolders(ContentStore contentStore, ISettingService settingService)
        {
            _contentStore = contentStore;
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
            var (path, error) = await WritableFolder.Prepare(folder);
            if (error != null)
                return error;
            if (WritableFolder.IsSame(path, _settingService.LoadSetting<FileStorageSettings>().Folder))
                return "The files of your notes are in this folder. Choose another one, so there are two copies of them.";

            await _settingService.SaveSetting(new BackupSettings { SecondFolder = path });
            return null;
        }

        /// <summary>
        /// Copies the backups and the files of the notes that the second folder doesn't have yet, and keeps the newest 30 backups there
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

                await _contentStore.CopyToSecondFolder(folder, GetOldestBackupTimeUtc(folder));
            }
            finally
            {
                _ = _copyLock.Release();
            }
        }

        /// <summary>
        /// Copies a file, and checks that the copy is the same
        /// </summary>
        internal static async Task Copy(string file, string copy)
        {
            var partialCopy = copy + PARTIAL;
            try
            {
                await using (var input = OpenRead(file))
                await using (var output = new FileStream(partialCopy, FileMode.Create))
                {
                    await input.CopyToAsync(output);
                    // Really on the drive, not only in the memory of the computer
                    output.Flush(flushToDisk: true);
                }

                if (await GetHash(file) != await GetHash(partialCopy))
                    throw new IOException($"The copy of {Path.GetFileName(file)} in {Path.GetDirectoryName(copy)} is not the same as the original.");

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

        // Someone can remove or play it at the same time
        private static FileStream OpenRead(string file) => new(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

        private static async Task<string> GetHash(string file)
        {
            await using var stream = OpenRead(file);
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

        /// <summary>
        /// When the oldest backup in this folder was made, or null when there is none
        /// </summary>
        public static DateTime? GetOldestBackupTimeUtc(string folder)
        {
            var name = GetBackups(folder).LastOrDefault()?.Name;
            if (name == null)
                return null;
            var time = Path.GetFileNameWithoutExtension(name)[^"yyyy-MM-dd_HHmmss".Length..];
            return DateTime.TryParseExact(time, "yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal | DateTimeStyles.AdjustToUniversal, out var result)
                ? result
                : null;
        }

        public static string DatabaseName =>
            (string)new DbConnectionStringBuilder { ConnectionString = DataSettingsManager.LoadSettings().ConnectionString }["Database"];

        // Only backups of this database, the newest first
        private static List<FileInfo> GetBackups(string folder, string extension = "")
        {
            var directory = new DirectoryInfo(folder);
            if (!directory.Exists)
                return [];

            var name = new Regex($@"^{Regex.Escape(DatabaseName)}_\d{{4}}-\d{{2}}-\d{{2}}_\d{{6}}\.dump{Regex.Escape(extension)}$");
            return directory.GetFiles()
                .Where(x => name.IsMatch(x.Name))
                .OrderByDescending(x => x.Name, StringComparer.Ordinal)
                .ToList();
        }
    }
}
