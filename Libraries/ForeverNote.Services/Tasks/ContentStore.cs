using ForeverNote.Core.Data.Postgres;
using ForeverNote.Core.Domain.Common;
using ForeverNote.Core.Domain.Media;
using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Extensions;
using ForeverNote.Services.Configuration;
using ForeverNote.Services.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ForeverNote.Services.Tasks
{
    /// <summary>
    /// The content of the images, recordings and files of the notes. It is in a folder, or in the database: in the column of
    /// its row, which is null when it is in the folder. The setting is only for new ones, so both can be in use.
    /// In the folder the name of a file is the id of its row, so nothing that someone entered becomes a path.
    /// A backup of the database doesn't have the files. What is deleted stays in the folder Deleted for as long as there is a
    /// backup from before that, so restoring that backup brings it back.
    /// </summary>
    public class ContentStore
    {
        private const string DELETED = "Deleted";
        private const string PARTIAL = ".partial";
        /// <summary>
        /// A new file is there before its row. This is also a margin for the times of the backups.
        /// </summary>
        private static readonly TimeSpan _margin = TimeSpan.FromDays(1);
        private static readonly Regex _name = new(@"^[0-9a-f]{24}\z");

        // Moving, copying and cleaning up, one at a time
        private static readonly SemaphoreSlim _lock = new(1, 1);

        private readonly ForeverNoteDbContext _context;
        private readonly ISettingService _settingService;
        private readonly ILogger<ContentStore> _logger;
        private readonly UsageLimits _usageLimits;
        private readonly List<string> _added = new();

        public ContentStore(ForeverNoteDbContext context, ISettingService settingService, ILogger<ContentStore> logger, UsageLimits usageLimits)
        {
            _usageLimits = usageLimits;
            _context = context;
            _settingService = settingService;
            _logger = logger;
        }

        private FileStorageSettings Settings => _settingService.LoadSetting<FileStorageSettings>();

        #region Folders

        /// <summary>
        /// Outside of wwwroot, so nobody can download them without signing in
        /// </summary>
        public static string DefaultFolder => Path.GetFullPath(Path.Combine(CommonPath.BaseDirectory, CommonPath.AppData, CommonPath.Param, "Files"));

        /// <summary>
        /// With the name of the database, so two apps can use the same folder
        /// </summary>
        private static string GetRootIn(string folder) => Path.Combine(folder, BackupFolders.DatabaseName + "_files");

        private static string GetRoot(string folder) => string.IsNullOrEmpty(folder) ? DefaultFolder : GetRootIn(folder);

        /// <summary>
        /// The folder of new files, and the ones that can have older files
        /// </summary>
        private List<string> GetRoots()
        {
            var settings = Settings;
            return settings.OldFolders.Prepend(settings.Folder).Select(GetRoot).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static string MakeRoot(string folder)
        {
            // Not made here: another drive can have the letter now
            if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
                throw new DirectoryNotFoundException($"The folder {folder} can't be found. Is its drive connected?");
            var root = GetRoot(folder);
            _ = Directory.CreateDirectory(root);
            return root;
        }

        private static List<FileInfo> GetFiles(string folder)
        {
            var directory = new DirectoryInfo(folder);
            return directory.Exists ? directory.GetFiles().Where(x => _name.IsMatch(x.Name)).ToList() : [];
        }

        private static string GetDeletedPath(string root, string id) => Path.Combine(Directory.CreateDirectory(Path.Combine(root, DELETED)).FullName, id);

        #endregion

        #region Used by the services

        /// <summary>
        /// Stores the content of a new image, recording or file
        /// </summary>
        /// <returns>What the column of the row has to be</returns>
        /// <exception cref="LimitException"></exception>
        public async Task<byte[]> Add(string id, byte[] content)
        {
            // Saving the row checks it too, but then the file is there already
            await _usageLimits.CheckSize();

            var settings = Settings;
            if (settings.InDatabase || content.Length == 0)
                return content;

            try
            {
                await Write(MakeRoot(settings.Folder), id, content);
                _added.Add(id);
                return null;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Better there than lost. The Settings page shows it, and can move it.
                _logger.LogWarning(exception, "Could not write a file in the folder, so it is stored in the database");
                return content;
            }
        }

        private static async Task Write(string root, string id, byte[] content)
        {
            var path = Path.Combine(root, id);
            await using (var output = new FileStream(path + PARTIAL, FileMode.Create))
            {
                await output.WriteAsync(content);
                output.Flush(flushToDisk: true);
            }
            File.Move(path + PARTIAL, path, overwrite: true);
        }

        /// <summary>
        /// Deletes what was added in this request, for when the rows were undone
        /// </summary>
        public void UndoAdded()
        {
            foreach (var id in _added)
                Try(() => File.Delete(Path.Combine(GetRoot(Settings.Folder), id)));
            _added.Clear();
        }

        /// <param name="getColumn">Reads the column of the row. That can be large, so only when it is needed.</param>
        /// <returns>Null when it is missing</returns>
        public async Task<Stream> Open(string id, Func<Task<byte[]>> getColumn)
        {
            return OpenFile(id, GetRoots())
                ?? (await getColumn() is { } content ? new MemoryStream(content, writable: false) : (Stream)null)
                // It was moved just now
                ?? OpenFile(id, GetRoots())
                // The database was restored on another computer, and the copy task didn't run yet
                ?? (_settingService.LoadSetting<BackupSettings>().SecondFolder is { } folder ? OpenFile(id, [GetRootIn(folder)]) : null);
        }

        /// <param name="column">The column of the row</param>
        /// <returns>Null when it is missing</returns>
        public async Task<byte[]> Read(string id, byte[] column)
        {
            if (column != null)
                return column;
            await using var stream = await Open(id, () => Task.FromResult<byte[]>(null));
            if (stream == null)
                return null;
            var content = new byte[stream.Length];
            await stream.ReadExactlyAsync(content);
            return content;
        }

        private FileStream OpenFile(string id, IEnumerable<string> roots)
        {
            if (!_name.IsMatch(id))
                return null;

            // Also what is in Deleted: after restoring a backup it isn't deleted anymore. Whoever asks has found its row.
            foreach (var path in roots.SelectMany(x => new[] { Path.Combine(x, id), Path.Combine(x, DELETED, id) }))
            {
                try
                {
                    // It can be moved or deleted while someone plays it
                    if (File.Exists(path))
                        return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 81920, FileOptions.Asynchronous);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    _logger.LogWarning(exception, "Could not open a file of a note");
                }
            }
            return null;
        }

        /// <summary>
        /// For after the rows are deleted
        /// </summary>
        public void Delete(IEnumerable<string> ids)
        {
            foreach (var root in GetRoots())
            {
                foreach (var file in ids.Where(x => _name.IsMatch(x)).Select(x => new FileInfo(Path.Combine(root, x))))
                    // When this fails, Tidy does it
                    Try(() => MoveToDeleted(root, file));
            }
        }

        private static void MoveToDeleted(string root, FileInfo file)
        {
            if (!file.Exists)
                return;
            // From now on, see Tidy
            file.LastWriteTimeUtc = DateTime.UtcNow;
            File.Move(file.FullName, GetDeletedPath(root, file.Name), overwrite: true);
        }

        private void Try(Action action)
        {
            try
            {
                action();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _logger.LogWarning(exception, "Could not delete a file of a note");
            }
        }

        #endregion

        #region The rows

        private enum Kind { File, Recording, Picture }

        private class Item
        {
            public string Id { get; set; }
            /// <summary>Null when it is in the folder</summary>
            public int? Length { get; set; }
            public Kind Kind { get; set; }
        }

        // Of all users: a file without a row is deleted, and this can run in a request of one of them
        private IQueryable<T> All<T>() where T : class => _context.Set<T>().IgnoreQueryFilters();

        private async Task<List<Item>> GetItems(CancellationToken cancellationToken = default)
        {
            var items = await All<NoteFile>()
                .Select(x => new Item { Id = x.Id, Length = x.Content == null ? null : x.Content.Length, Kind = Kind.File }).ToListAsync(cancellationToken);
            items.AddRange(await All<NoteRecording>()
                .Select(x => new Item { Id = x.Id, Length = x.Content == null ? null : x.Content.Length, Kind = Kind.Recording }).ToListAsync(cancellationToken));
            items.AddRange(await All<Picture>()
                .Select(x => new Item { Id = x.Id, Length = x.PictureBinary == null ? null : x.PictureBinary.Length, Kind = Kind.Picture }).ToListAsync(cancellationToken));
            // Old rows of before ForeverNote had images are empty
            return items.Where(x => x.Length != 0).ToList();
        }

        private async Task<HashSet<string>> GetIdsInFolder()
        {
            return (await GetItems()).Where(x => x.Length == null).Select(x => x.Id).ToHashSet();
        }

        private Task<byte[]> GetColumn(Item item, CancellationToken cancellationToken) => item.Kind switch
        {
            Kind.File => All<NoteFile>().Where(x => x.Id == item.Id).Select(x => x.Content).FirstOrDefaultAsync(cancellationToken),
            Kind.Recording => All<NoteRecording>().Where(x => x.Id == item.Id).Select(x => x.Content).FirstOrDefaultAsync(cancellationToken),
            _ => All<Picture>().Where(x => x.Id == item.Id).Select(x => x.PictureBinary).FirstOrDefaultAsync(cancellationToken),
        };

        /// <summary>
        /// Stores the size of images and recordings from before that was done. The ones in the database were done by the migration.
        /// What is on a drive that isn't connected waits for the next time.
        /// </summary>
        public async Task MeasureSizes()
        {
            foreach (var id in await All<Picture>().Where(x => x.Size == null).Select(x => x.Id).ToListAsync())
                if (GetSize(id) is { } size)
                    _ = await All<Picture>().Where(x => x.Id == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Size, size));
            foreach (var id in await All<NoteRecording>().Where(x => x.Size == null).Select(x => x.Id).ToListAsync())
                if (GetSize(id) is { } size)
                    _ = await All<NoteRecording>().Where(x => x.Id == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Size, size));
        }

        private long? GetSize(string id)
        {
            using var file = OpenFile(id, GetRoots());
            return file?.Length;
        }

        /// <returns>False when the row was deleted in the meantime</returns>
        private async Task<bool> SetColumn(Item item, byte[] content) => await (item.Kind switch
        {
            Kind.File => All<NoteFile>().Where(x => x.Id == item.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Content, content)),
            Kind.Recording => All<NoteRecording>().Where(x => x.Id == item.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Content, content)),
            _ => All<Picture>().Where(x => x.Id == item.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.PictureBinary, content)),
        }) > 0;

        #endregion

        #region Used by the Settings page

        /// <summary>
        /// Changes where new files go. The ones that are there already stay readable where they are, until Move.
        /// </summary>
        /// <returns>What is wrong with the folder, or null when it is saved</returns>
        public async Task<string> Save(bool inDatabase, string folder)
        {
            var (path, error) = await WritableFolder.Prepare(folder);
            if (error != null)
                return error;
            if (WritableFolder.IsSame(path, _settingService.LoadSetting<BackupSettings>().SecondFolder))
                return "This is the second backup folder. Choose another one, so there are two copies of your files.";

            await _lock.WaitAsync();
            try
            {
                var settings = Settings;
                await _settingService.SaveSetting(new FileStorageSettings
                {
                    InDatabase = inDatabase,
                    Folder = path,
                    OldFolders = settings.OldFolders.Append(settings.Folder ?? "")
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Where(x => !string.Equals(x, path ?? "", StringComparison.OrdinalIgnoreCase))
                        .ToList(),
                });
                return null;
            }
            finally
            {
                _ = _lock.Release();
            }
        }

        public async Task<ContentStatus> GetStatus()
        {
            var settings = Settings;
            var root = GetRoot(settings.Folder);
            var files = new Dictionary<string, long>();
            foreach (var file in GetRoots().SelectMany(x => GetFiles(x).Concat(GetFiles(Path.Combine(x, DELETED)))))
                _ = files.TryAdd(file.Name, file.Length);
            var current = GetFiles(root).Select(x => x.Name).ToHashSet();

            var items = await GetItems();
            var inFolder = items.Where(x => x.Length == null && files.ContainsKey(x.Id)).ToList();
            var inDatabase = items.Where(x => x.Length != null).ToList();
            return new ContentStatus
            {
                InDatabase = settings.InDatabase,
                Folder = settings.Folder,
                InFolderCount = inFolder.Count,
                InFolderBytes = inFolder.Sum(x => files[x.Id]),
                InDatabaseCount = inDatabase.Count,
                InDatabaseBytes = inDatabase.Sum(x => (long)x.Length),
                MissingCount = items.Count - inFolder.Count - inDatabase.Count,
                ToMoveCount = settings.InDatabase ? inFolder.Count : inDatabase.Count + inFolder.Count(x => !current.Contains(x.Id)),
                IsFolderAway = !string.IsNullOrEmpty(settings.Folder) && !Directory.Exists(settings.Folder),
                FreeBytes = GetFreeBytes(root),
            };
        }

        private static long? GetFreeBytes(string root)
        {
            try
            {
                return new DriveInfo(Path.GetPathRoot(root)).AvailableFreeSpace;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // Not a drive, but a folder of another computer
                return null;
            }
        }

        /// <summary>
        /// Moves everything to where new files go. At every moment there is a complete copy, so it can stop halfway.
        /// </summary>
        public async Task Move(CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            try
            {
                var settings = Settings;
                var root = MakeRoot(settings.Folder);

                var away = new List<string>();
                foreach (var folder in settings.OldFolders)
                {
                    if (folder != "" && !Directory.Exists(folder))
                        away.Add(folder);
                    else
                        await MoveFolder(GetRoot(folder), root, cancellationToken);
                }

                foreach (var item in await GetItems(cancellationToken))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (settings.InDatabase && item.Length == null)
                    {
                        await using var stream = OpenFile(item.Id, [root]);
                        if (stream == null)
                            continue;
                        var content = new byte[stream.Length];
                        await stream.ReadExactlyAsync(content, cancellationToken);
                        if (await SetColumn(item, content))
                            // Not gone: the backups of before this need it
                            Try(() => MoveToDeleted(root, new FileInfo(Path.Combine(root, item.Id))));
                    }
                    else if (!settings.InDatabase && item.Length != null && await GetColumn(item, cancellationToken) is { } content)
                    {
                        await Write(root, item.Id, content);
                        if (!await SetColumn(item, null))
                            File.Delete(Path.Combine(root, item.Id));
                    }
                }

                // Of a drive that is gone for good, the files can be back from the second backup folder
                var here = GetFiles(root).Concat(GetFiles(Path.Combine(root, DELETED))).Select(x => x.Name).ToHashSet();
                var isComplete = (await GetIdsInFolder()).IsSubsetOf(here);
                await _settingService.SaveSetting(new FileStorageSettings
                {
                    InDatabase = settings.InDatabase,
                    Folder = settings.Folder,
                    OldFolders = isComplete ? new() : away,
                });
                if (away.Count > 0 && !isComplete)
                    throw new DirectoryNotFoundException($"The folder {away[0]} can't be found. Is its drive connected?");
            }
            finally
            {
                _ = _lock.Release();
            }
        }

        private static async Task MoveFolder(string from, string to, CancellationToken cancellationToken)
        {
            foreach (var (source, target) in new[] { (from, to), (Path.Combine(from, DELETED), Path.Combine(to, DELETED)) })
            {
                foreach (var file in GetFiles(source))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    _ = Directory.CreateDirectory(target);
                    if (await CopyIfExists(file, Path.Combine(target, file.Name)))
                        File.Delete(file.FullName);
                }
            }
            // The outer one goes last
            foreach (var folder in new[] { Path.Combine(from, DELETED), from })
            {
                if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
                    Directory.Delete(folder);
            }
        }

        /// <returns>False when someone deleted it in the meantime</returns>
        private static async Task<bool> CopyIfExists(FileInfo file, string copy)
        {
            try
            {
                await BackupFolders.Copy(file.FullName, copy);
                // Of a deleted file it is when that was
                File.SetLastWriteTimeUtc(copy, file.LastWriteTimeUtc);
                return true;
            }
            catch (FileNotFoundException) when (!File.Exists(file.FullName))
            {
                return false;
            }
        }

        #endregion

        #region Used by the backups

        /// <summary>
        /// Copies the files that the second backup folder doesn't have yet, and brings back the ones that are missing here
        /// </summary>
        public async Task CopyToSecondFolder(string folder, DateTime? oldestBackupUtc)
        {
            await _lock.WaitAsync();
            try
            {
                var target = GetRootIn(folder);
                var copies = GetFiles(target).ToDictionary(x => x.Name, x => x.Length);
                var deletedCopies = GetFiles(Path.Combine(target, DELETED)).Select(x => x.Name).ToHashSet();
                var here = new HashSet<string>();
                var damaged = 0;

                foreach (var root in GetRoots())
                {
                    foreach (var file in GetFiles(root))
                    {
                        _ = here.Add(file.Name);
                        if (copies.TryGetValue(file.Name, out var length))
                        {
                            if (length != file.Length)
                                damaged++;
                            continue;
                        }
                        _ = Directory.CreateDirectory(target);
                        if (deletedCopies.Contains(file.Name))
                            File.Move(Path.Combine(target, DELETED, file.Name), Path.Combine(target, file.Name));
                        else
                            _ = await CopyIfExists(file, Path.Combine(target, file.Name));
                    }

                    // A backup can have the row of a file that was deleted before it was copied
                    foreach (var file in GetFiles(Path.Combine(root, DELETED)))
                    {
                        _ = here.Add(file.Name);
                        if (!copies.ContainsKey(file.Name) && !deletedCopies.Contains(file.Name) && !IsExpired(file, oldestBackupUtc))
                            _ = await CopyIfExists(file, GetDeletedPath(target, file.Name));
                    }
                }

                // The database was restored on another computer
                var ids = await GetIdsInFolder();
                var missing = ids.Where(x => !here.Contains(x)).ToList();
                foreach (var id in missing)
                {
                    var copy = new[] { Path.Combine(target, id), Path.Combine(target, DELETED, id) }.FirstOrDefault(File.Exists);
                    if (copy != null)
                        await BackupFolders.Copy(copy, Path.Combine(MakeRoot(Settings.Folder), id));
                }

                Tidy(target, ids, oldestBackupUtc);

                if (damaged > 0)
                    throw new IOException($"{damaged} of the files of your notes have another size than their copy in {target}. One of the two is damaged, so nothing was replaced.");
            }
            finally
            {
                _ = _lock.Release();
            }
        }

        /// <summary>
        /// Deletes the files that no note and no backup needs anymore
        /// </summary>
        public async Task Tidy(DateTime? oldestBackupUtc)
        {
            await _lock.WaitAsync();
            try
            {
                var ids = await GetIdsInFolder();
                foreach (var root in GetRoots())
                    Tidy(root, ids, oldestBackupUtc);
            }
            finally
            {
                _ = _lock.Release();
            }
        }

        private void Tidy(string root, HashSet<string> ids, DateTime? oldestBackupUtc)
        {
            // Without a row: the app stopped halfway, or an older backup was restored. The backup of before that needs them.
            foreach (var file in GetFiles(root).Where(x => !ids.Contains(x.Name) && x.LastWriteTimeUtc < DateTime.UtcNow - _margin))
                Try(() => MoveToDeleted(root, file));

            foreach (var file in GetFiles(Path.Combine(root, DELETED)))
            {
                // Restoring a backup brought its row back
                if (ids.Contains(file.Name))
                    Try(() => File.Move(file.FullName, Path.Combine(root, file.Name), overwrite: true));
                else if (IsExpired(file, oldestBackupUtc))
                    Try(file.Delete);
            }

            foreach (var folder in new[] { root, Path.Combine(root, DELETED) }.Where(Directory.Exists))
            {
                foreach (var file in new DirectoryInfo(folder).GetFiles("*" + PARTIAL).Where(x => x.LastWriteTimeUtc < DateTime.UtcNow - _margin))
                    Try(file.Delete);
            }
        }

        /// <summary>
        /// Whether a file was deleted before the oldest backup, so none of the backups has its row
        /// </summary>
        private static bool IsExpired(FileInfo deletedFile, DateTime? oldestBackupUtc)
        {
            return deletedFile.LastWriteTimeUtc < oldestBackupUtc - _margin;
        }

        #endregion
    }

    /// <summary>
    /// Where the images, recordings and files of the notes are now
    /// </summary>
    public class ContentStatus
    {
        public bool InDatabase { get; set; }
        /// <summary>Null for the one in App_Data</summary>
        public string Folder { get; set; }
        public int InFolderCount { get; set; }
        public long InFolderBytes { get; set; }
        public int InDatabaseCount { get; set; }
        public long InDatabaseBytes { get; set; }
        /// <summary>Not where new files go</summary>
        public int ToMoveCount { get; set; }
        /// <summary>In the list of files, but not in a folder</summary>
        public int MissingCount { get; set; }
        /// <summary>Its drive isn't connected</summary>
        public bool IsFolderAway { get; set; }
        /// <summary>Of the drive with the folder, or null when it isn't known</summary>
        public long? FreeBytes { get; set; }
    }
}
