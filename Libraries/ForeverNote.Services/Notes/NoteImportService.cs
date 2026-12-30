using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ForeverNote.Core.Caching;
using ForeverNote.Core.Data;
using ForeverNote.Core.Data.Postgres;
using ForeverNote.Core.Domain.Notebooks;
using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Domain.Projects;
using ForeverNote.Services.Notebooks;
using ForeverNote.Services.Tasks;

namespace ForeverNote.Services.Notes
{
    public partial class NoteImportService : INoteImportService
    {
        // A small ZIP file can hold a file that doesn't fit in memory
        private const long MAX_DATA_BYTES = 256L * 1024 * 1024;
        private const long MAX_IMAGE_BYTES = 64L * 1024 * 1024;
        private const long MAX_RECORDING_BYTES = (NoteRecordingService.MAX_MEGABYTES + 1) * 1024L * 1024;

        private const long MAX_FILE_BYTES = (NoteFileService.MAX_MEGABYTES + 1) * 1024L * 1024;

        private static readonly uint[] _crcTable = CreateCrcTable();

        // One at a time, so two imports of the same file don't both add the notes
        private static readonly SemaphoreSlim _lock = new(1, 1);

        private readonly ForeverNoteDbContext _context;
        private readonly OwnedIds _ownedIds;
        private readonly ICacheBase _cacheBase;
        private readonly IRepository<Note> _noteRepository;
        private readonly INotebookService _notebookService;
        private readonly INotebookPictureService _notebookPictureService;
        private readonly INoteService _noteService;
        private readonly INoteImageService _noteImageService;
        private readonly INoteRecordingService _noteRecordingService;
        private readonly INoteFileService _noteFileService;
        private readonly ContentStore _contentStore;
        private readonly IRepository<Project> _projectRepository;
        private readonly IRepository<ProjectTask> _taskRepository;
        private readonly IRepository<TaskCompletion> _completionRepository;
        private readonly IRepository<Hat> _hatRepository;
        private readonly IRepository<BingoCard> _bingoRepository;
        private readonly IRepository<NoteAlert> _alertRepository;

        public NoteImportService(
            ForeverNoteDbContext context,
            OwnedIds ownedIds,
            ICacheBase cacheBase,
            IRepository<Note> noteRepository,
            INotebookService notebookService,
            INotebookPictureService notebookPictureService,
            INoteService noteService,
            INoteImageService noteImageService,
            INoteRecordingService noteRecordingService,
            INoteFileService noteFileService,
            ContentStore contentStore,
            IRepository<Project> projectRepository,
            IRepository<ProjectTask> taskRepository,
            IRepository<TaskCompletion> completionRepository,
            IRepository<Hat> hatRepository,
            IRepository<BingoCard> bingoRepository,
            IRepository<NoteAlert> alertRepository
        )
        {
            _context = context;
            _ownedIds = ownedIds;
            _cacheBase = cacheBase;
            _noteRepository = noteRepository;
            _notebookService = notebookService;
            _notebookPictureService = notebookPictureService;
            _noteService = noteService;
            _noteImageService = noteImageService;
            _noteRecordingService = noteRecordingService;
            _noteFileService = noteFileService;
            _contentStore = contentStore;
            _projectRepository = projectRepository;
            _taskRepository = taskRepository;
            _completionRepository = completionRepository;
            _hatRepository = hatRepository;
            _bingoRepository = bingoRepository;
            _alertRepository = alertRepository;
        }

        public async Task<NoteImportResult> Import(Stream input, CancellationToken cancellationToken = default)
        {
            await _lock.WaitAsync(cancellationToken);
            var isUndone = true;
            try
            {
                await using var zip = await OpenZip(input, cancellationToken);
                var files = GetFiles(zip);
                var data = await ReadData(files, cancellationToken);
                await ReplaceIdsOfOthers(data, cancellationToken);
                var result = new NoteImportResult();

                // The repositories use the same context, so this is for everything below
                await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
                var notebookIds = await ImportNotebooks(data, files, result, cancellationToken);
                var noteIds = await ImportNotes(data, files, notebookIds, result, cancellationToken);
                await ImportTasks(data, notebookIds, noteIds, result, cancellationToken);
                result.ExportedOnUtc = GetTime(data.ExportedOnUtc);
                result.Settings = data.Settings;
                if (result.Settings != null)
                    result.Settings.ScratchpadNoteId = noteIds.GetValueOrDefault(result.Settings.ScratchpadNoteId ?? "");
                // When this fails it isn't sure what is in the database
                isUndone = false;
                await transaction.CommitAsync(cancellationToken);

                return result;
            }
            catch (Exception exception) when (exception is InvalidDataException or JsonException)
            {
                throw new NoteImportException("The file is damaged. Nothing was imported.", exception);
            }
            finally
            {
                if (isUndone)
                    _contentStore.UndoAdded();
                // It can have things that were undone, or lack things that others couldn't see yet
                await _cacheBase.Clear();
                _ = _lock.Release();
            }
        }

        private static async Task<ZipArchive> OpenZip(Stream input, CancellationToken cancellationToken)
        {
            try
            {
                return await ZipArchive.CreateAsync(input, ZipArchiveMode.Read, leaveOpen: true, entryNameEncoding: null, cancellationToken);
            }
            // A file that is very small gives the other one
            catch (Exception exception) when (exception is InvalidDataException or ArgumentOutOfRangeException)
            {
                throw new NoteImportException("This isn't a ZIP file, or it is damaged.", exception);
            }
        }

        /// <summary>
        /// The files by their path in the export
        /// </summary>
        private static Dictionary<string, ZipArchiveEntry> GetFiles(ZipArchive zip)
        {
            var files = new Dictionary<string, ZipArchiveEntry>();
            foreach (var entry in zip.Entries)
                _ = files.TryAdd(entry.FullName.Replace('\\', '/'), entry);
            if (files.ContainsKey(NoteExportData.FILE_NAME))
                return files;

            // Someone extracted the export, and made a new ZIP file of the folder
            var path = files.Keys.FirstOrDefault(x => x.IndexOf('/') == x.LastIndexOf('/') && x.EndsWith("/" + NoteExportData.FILE_NAME));
            if (path == null)
            {
                throw new NoteImportException(
                    $"There is no {NoteExportData.FILE_NAME} in this file. Only exports of ForeverNote have it, and older ones don't.");
            }
            var folder = path[..^NoteExportData.FILE_NAME.Length];
            return files.Where(x => x.Key.StartsWith(folder)).ToDictionary(x => x.Key[folder.Length..], x => x.Value);
        }

        private static async Task<NoteExportData> ReadData(Dictionary<string, ZipArchiveEntry> files, CancellationToken cancellationToken)
        {
            var content = await Read(files[NoteExportData.FILE_NAME], MAX_DATA_BYTES, cancellationToken)
                ?? throw new NoteImportException($"The {NoteExportData.FILE_NAME} in this file is too large.");
            // Another program may have put a byte order mark in front
            var json = content.AsSpan();
            if (json.StartsWith("\uFEFF"u8))
                json = json[3..];
            var data = JsonSerializer.Deserialize<NoteExportData>(json, NoteExportData.JsonOptions);

            if (data?.Format != NoteExportData.FORMAT)
                throw new NoteImportException("This isn't an export of ForeverNote.");
            if (data.Version > NoteExportData.VERSION)
                throw new NoteImportException("This export was made by a newer version of ForeverNote.");

            data.Notebooks = data.Notebooks?.Where(x => x != null).ToList() ?? new();
            data.Notes = data.Notes?.Where(x => x != null).ToList() ?? new();
            data.Projects = data.Projects?.Where(x => x != null).ToList() ?? new();
            data.Tasks = data.Tasks?.Where(x => x != null).ToList() ?? new();
            data.Hats = data.Hats?.Where(x => x != null).ToList() ?? new();
            return data;
        }

        /// <summary>
        /// Another user can have imported the same file. Then what is in it gets other ids here, also in the links between the notes and tasks.
        /// </summary>
        private async Task ReplaceIdsOfOthers(NoteExportData data, CancellationToken cancellationToken)
        {
            var ids = data.Notebooks.Select(x => x.Id).Concat(data.Notes.Select(x => x.Id)).Concat(data.Projects.Select(x => x.Id))
                .Concat(data.Tasks.Select(x => x.Id)).Concat(data.Hats.Select(x => x.Id));
            var replacements = await _ownedIds.GetReplacements(ids, cancellationToken);
            if (replacements.Count == 0)
                return;

            string Get(string id) => replacements.GetValueOrDefault(id ?? "", id);
            List<string> GetAll(List<string> list) => list?.Select(Get).ToList();

            foreach (var notebook in data.Notebooks)
                (notebook.Id, notebook.ParentId) = (Get(notebook.Id), Get(notebook.ParentId));
            foreach (var note in data.Notes)
            {
                (note.Id, note.NotebookId) = (Get(note.Id), Get(note.NotebookId));
                if (note.Body != null)
                    note.Body = Regex.Replace(note.Body, @"\b[0-9a-fA-F]{24}\b", x => Get(x.Value));
            }
            foreach (var project in data.Projects)
                (project.Id, project.ParentId, project.NotebookId) = (Get(project.Id), Get(project.ParentId), Get(project.NotebookId));
            foreach (var task in data.Tasks)
                (task.Id, task.ProjectId, task.NoteIds) = (Get(task.Id), Get(task.ProjectId), GetAll(task.NoteIds));
            foreach (var hat in data.Hats)
                (hat.Id, hat.ProjectIds) = (Get(hat.Id), GetAll(hat.ProjectIds));
            if (data.Bingo != null)
                (data.Bingo.TaskIds, data.Bingo.HatId, data.Bingo.RewardId) = (GetAll(data.Bingo.TaskIds), Get(data.Bingo.HatId), Get(data.Bingo.RewardId));
            if (data.Settings != null)
                data.Settings.ScratchpadNoteId = Get(data.Settings.ScratchpadNoteId);
        }

        /// <returns>Null when it is larger than allowed</returns>
        private static async Task<byte[]> Read(ZipArchiveEntry entry, long maxBytes, CancellationToken cancellationToken)
        {
            // The length in the ZIP file can be wrong, so count too
            if (entry.Length > maxBytes)
                return null;

            using var content = new MemoryStream();
            await using var stream = await entry.OpenAsync(cancellationToken);
            var buffer = new byte[81920];
            int count;
            while ((count = await stream.ReadAsync(buffer, cancellationToken)) > 0)
            {
                if (content.Length + count > maxBytes)
                    return null;
                content.Write(buffer, 0, count);
            }

            // ZipArchive doesn't check this
            var bytes = content.ToArray();
            if (GetCrc32(bytes) != entry.Crc32)
                throw new InvalidDataException($"The checksum of {entry.FullName} is wrong.");
            return bytes;
        }

        private static uint GetCrc32(byte[] bytes)
        {
            var crc = uint.MaxValue;
            foreach (var value in bytes)
                crc = _crcTable[(byte)(crc ^ value)] ^ (crc >> 8);
            return ~crc;
        }

        private static uint[] CreateCrcTable()
        {
            var table = new uint[256];
            for (uint i = 0; i < table.Length; i++)
            {
                var value = i;
                for (var bit = 0; bit < 8; bit++)
                    value = (value & 1) == 1 ? 0xEDB88320 ^ (value >> 1) : value >> 1;
                table[i] = value;
            }
            return table;
        }

        /// <returns>The ids that the notebooks have in the app, by the ids in the export</returns>
        private async Task<Dictionary<string, string>> ImportNotebooks(
            NoteExportData data, Dictionary<string, ZipArchiveEntry> files, NoteImportResult result, CancellationToken cancellationToken)
        {
            var existing = (await _notebookService.GetAllNotebooks()).ToList();
            var inbox = await _notebookService.GetInbox();
            var ids = new Dictionary<string, string>();
            var notebooks = new Dictionary<string, NoteExportData.NotebookData>();
            foreach (var notebook in data.Notebooks.Where(x => !string.IsNullOrEmpty(x.Id)))
                _ = notebooks.TryAdd(notebook.Id, notebook);

            foreach (var id in notebooks.Keys)
                _ = await ImportNotebook(id, new HashSet<string>());
            return ids;

            // The notebook that it is in goes first
            async Task<string> ImportNotebook(string id, HashSet<string> children)
            {
                if (ids.TryGetValue(id ?? "", out var newId))
                    return newId;
                // At the top level, also when it is inside itself
                if (!notebooks.TryGetValue(id ?? "", out var notebook) || !children.Add(id))
                    return "";

                var found = existing.FirstOrDefault(x => x.Id == id) ?? (notebook.IsInbox ? inbox : null);
                if (found == null)
                {
                    var parentId = await ImportNotebook(notebook.ParentId, children);
                    var name = Clean(notebook.Name)?.Trim();
                    found = existing.FirstOrDefault(x =>
                        (x.ParentNotebookId ?? "") == parentId && string.Equals(x.Name?.Trim() ?? "", name ?? "", StringComparison.OrdinalIgnoreCase));
                    if (found == null)
                    {
                        found = new Notebook
                        {
                            Id = GetId(id),
                            ParentNotebookId = parentId,
                            Name = name,
                            Description = Clean(notebook.Description),
                            DisplayOrder = notebook.GetSortOrder(),
                            IsInbox = notebook.IsInbox,
                            CreatedOnUtc = GetTime(notebook.CreatedOnUtc),
                            UpdatedOnUtc = GetTime(notebook.UpdatedOnUtc),
                        };
                        if (notebook.IsInbox)
                            inbox = found;
                        await _notebookService.InsertNotebook(found);
                        existing.Add(found);
                        result.NotebooksAdded++;

                        if (!string.IsNullOrEmpty(notebook.Picture))
                        {
                            var content = files.TryGetValue(notebook.Picture, out var file) ? await Read(file, MAX_IMAGE_BYTES, cancellationToken) : null;
                            if (content != null && await _notebookPictureService.SetPicture(found, content))
                                result.ImagesAdded++;
                            else
                                result.ImagesMissing++;
                        }
                    }
                }
                ids[id] = found.Id;
                return found.Id;
            }
        }

        /// <returns>The ids that the notes have in the app, by the ids in the export</returns>
        private async Task<Dictionary<string, string>> ImportNotes(
            NoteExportData data, Dictionary<string, ZipArchiveEntry> files, Dictionary<string, string> notebookIds,
            NoteImportResult result, CancellationToken cancellationToken)
        {
            var existing = _noteRepository.Table.Select(x => new { x.Id, x.IsDeleted, x.Title, x.Body }).ToList();
            var isInTrash = existing.ToDictionary(x => x.Id, x => x.IsDeleted);
            var texts = existing.Where(x => !x.IsDeleted).DistinctBy(x => (x.Title ?? "", x.Body ?? "")).ToDictionary(x => (x.Title ?? "", x.Body ?? ""), x => x.Id);
            var ids = new Dictionary<string, string>();

            foreach (var item in data.Notes)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var images = item.Images?.Where(x => x != null).ToList() ?? new();
                // Exports from before there were recordings or files don't have these lists
                var recordings = item.Recordings?.Where(x => x != null).ToList() ?? new();
                var noteFiles = item.Files?.Where(x => x != null).ToList() ?? new();
                if (isInTrash.TryGetValue(item.Id ?? "", out var isDeleted))
                {
                    if (isDeleted)
                        result.NotesInTrash++;
                    else
                        result.NotesSkipped++;
                    _ = ids.TryAdd(item.Id, item.Id);
                    continue;
                }

                var note = new Note
                {
                    Id = GetId(item.Id),
                    NotebookId = notebookIds.GetValueOrDefault(item.NotebookId ?? ""),
                    Title = Clean(item.Title),
                    Body = Clean(item.Body),
                    BodyIsHtml = item.BodyIsHtml,
                    ShowOnHomePage = item.IsPinned,
                    CreatedOnUtc = GetTime(item.CreatedOnUtc),
                    UpdatedOnUtc = GetTime(item.UpdatedOnUtc),
                    LastViewedOn = GetTime(item.LastViewedOnUtc),
                };
                // The same note, but not from this export. Images, recordings and files can't be compared, so with those it is added.
                if (images.Count == 0 && recordings.Count == 0 && noteFiles.Count == 0 && texts.TryGetValue((note.Title ?? "", note.Body ?? ""), out var sameId))
                {
                    result.NotesSkipped++;
                    _ = ids.TryAdd(item.Id ?? "", sameId);
                    continue;
                }

                await _noteService.SetTags(note, string.Join(',', item.Tags ?? new()));
                foreach (var image in images)
                {
                    var content = files.TryGetValue(image.File ?? "", out var file)
                        ? await Read(file, MAX_IMAGE_BYTES, cancellationToken)
                        : null;
                    if (content != null && await _noteImageService.AddImageToNewNote(note, content, Clean(image.Title), Clean(image.Description)))
                        result.ImagesAdded++;
                    else
                        result.ImagesMissing++;
                }
                foreach (var recording in recordings)
                {
                    var content = files.TryGetValue(recording.File ?? "", out var file)
                        ? await Read(file, MAX_RECORDING_BYTES, cancellationToken)
                        : null;
                    if (content != null && await _noteRecordingService.AddRecordingToNewNote(note, content, recording.Title, recording.DurationSeconds, GetTime(recording.CreatedOnUtc)))
                        result.RecordingsAdded++;
                    else
                        result.RecordingsMissing++;
                }
                foreach (var noteFile in noteFiles)
                {
                    var content = files.TryGetValue(noteFile.File ?? "", out var file)
                        ? await Read(file, MAX_FILE_BYTES, cancellationToken)
                        : null;
                    if (content == null)
                    {
                        result.FilesMissing++;
                        continue;
                    }
                    await _noteFileService.AddFileToNewNote(note, content, noteFile.Name, GetTime(noteFile.CreatedOnUtc));
                    result.FilesAdded++;
                }
                await _noteService.InsertNoteAsync(note);
                await ImportAlerts(note, item.Alerts, result);
                _ = ids.TryAdd(item.Id ?? "", note.Id);
                // The export could have it twice
                isInTrash[note.Id] = false;
                result.NotesAdded++;
            }
            return ids;
        }

        // The id is part of web addresses, so it can't be just anything
        private static string GetId(string id)
        {
            return id != null && Regex.IsMatch(id, "^[0-9a-fA-F]{24}\\z") ? id : null; // Null makes a new one
        }

        // Postgres text can't contain \0
        private static string Clean(string text) => text?.Replace("\0", "");

        private static DateTime GetTime(DateTime time)
        {
            return time.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(time, DateTimeKind.Utc) : time.ToUniversalTime();
        }
    }
}
