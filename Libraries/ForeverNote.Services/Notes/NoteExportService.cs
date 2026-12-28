using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Notebooks;
using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Domain.Projects;
using ForeverNote.Services.Alerts;
using ForeverNote.Services.Notebooks;
using ForeverNote.Services.Projects;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ForeverNote.Services.Notes
{
    public partial class NoteExportService : INoteExportService
    {
        // Short, because Windows has trouble with long paths
        private const int MAX_NAME_LENGTH = 50;
        private const string INDEX = "index.html";

        // Windows doesn't allow these as file names, not even with an extension
        private static readonly HashSet<string> _reservedNames = new(
            new[] { "CON", "PRN", "AUX", "NUL" }
                .Concat(Enumerable.Range(0, 10).SelectMany(x => new[] { $"COM{x}", $"LPT{x}" })),
            StringComparer.OrdinalIgnoreCase);

        private readonly INotebookService _notebookService;
        private readonly INotebookPictureService _notebookPictureService;
        private readonly INoteService _noteService;
        private readonly INoteImageService _noteImageService;
        private readonly INoteRecordingService _noteRecordingService;
        private readonly INoteFileService _noteFileService;
        private readonly NoteAlertService _noteAlertService;
        private readonly ProjectService _projectService;
        private readonly HatService _hatService;
        private readonly BingoService _bingoService;
        private readonly IRepository<TaskCompletion> _completionRepository;

        public NoteExportService(
            INotebookService notebookService,
            INotebookPictureService notebookPictureService,
            INoteService noteService,
            INoteImageService noteImageService,
            INoteRecordingService noteRecordingService,
            INoteFileService noteFileService,
            NoteAlertService noteAlertService,
            ProjectService projectService,
            HatService hatService,
            BingoService bingoService,
            IRepository<TaskCompletion> completionRepository
        )
        {
            _notebookService = notebookService;
            _notebookPictureService = notebookPictureService;
            _noteService = noteService;
            _noteImageService = noteImageService;
            _noteRecordingService = noteRecordingService;
            _noteFileService = noteFileService;
            _noteAlertService = noteAlertService;
            _projectService = projectService;
            _hatService = hatService;
            _bingoService = bingoService;
            _completionRepository = completionRepository;
        }

        public async Task Export(Stream output, NoteExportData.SettingsData settings, CancellationToken cancellationToken = default)
        {
            var notebooks = (await _notebookService.GetAllNotebooks()).ToList();
            var notebooksById = notebooks.ToDictionary(x => x.Id);
            var notes = await _noteService.GetAllNotes(eNoteOrderBy.TitleAscending);
            // Notes of which the notebook is gone are at the top level, just like in the app
            var notesByNotebook = notes.ToLookup(x => notebooksById.ContainsKey(x.NotebookId ?? "") ? x.NotebookId : "");
            var exported = new HashSet<string>();
            var index = new StringBuilder();
            var notePaths = new Dictionary<string, string>();
            var projects = await _projectService.GetProjects();
            var tasks = await _projectService.GetTasks();
            var data = new NoteExportData
            {
                Format = NoteExportData.FORMAT,
                Version = NoteExportData.VERSION,
                ExportedOnUtc = DateTime.UtcNow,
                Settings = settings,
                Notebooks = notebooks.Select(x => new NoteExportData.NotebookData
                {
                    Id = x.Id,
                    ParentId = x.ParentNotebookId,
                    Name = x.Name,
                    Description = x.Description,
                    IsInbox = x.IsInbox,
                    DisplayOrder = x.DisplayOrder,
                    CreatedOnUtc = x.CreatedOnUtc,
                    UpdatedOnUtc = x.UpdatedOnUtc,
                }).ToList(),
            };

            await using var zip = await ZipArchive.CreateAsync(output, ZipArchiveMode.Create, leaveOpen: true, entryNameEncoding: null, cancellationToken);

            index.Append("<ul>\n");
            var rootNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { INDEX, NoteExportData.FILE_NAME };
            var projectsFolder = projects.Count + tasks.Count > 0 ? GetFileName("Projects", "", rootNames) + "/" : null;
            foreach (var notebook in notebooks.Where(x => !notebooksById.ContainsKey(x.ParentNotebookId ?? "")))
                await ExportNotebook(notebook, "", rootNames, Array.Empty<string>());
            // Notebooks that are inside each other. The app doesn't allow that, but nothing may be left out.
            foreach (var notebook in notebooks)
                await ExportNotebook(notebook, "", rootNames, Array.Empty<string>());
            await ExportNotes("", "", rootNames, Array.Empty<string>());
            index.Append("</ul>\n");
            await ExportTasks(zip, data, index, projects, tasks, notebooksById, notes, notePaths, projectsFolder, cancellationToken);

            var summary = $"{Count(notes.Count, "note")} in {Count(notebooks.Count, "notebook")}, {Count(projects.Count, "project")} and {Count(tasks.Count, "task")}, exported on {Format(DateTime.UtcNow)}";
            await AddPage(zip, INDEX, "ForeverNote", $"<p class=\"info\">{summary}</p>\n{index}", DateTime.UtcNow, cancellationToken);

            await using (var stream = await zip.CreateEntry(NoteExportData.FILE_NAME).OpenAsync(cancellationToken))
                await JsonSerializer.SerializeAsync(stream, data, NoteExportData.JsonOptions, cancellationToken);

            async Task ExportNotebook(Notebook notebook, string parentPath, HashSet<string> parentNames, string[] parentTitles)
            {
                if (!exported.Add(notebook.Id))
                    return;

                var path = parentPath + GetFileName(notebook.Name, "", parentNames) + "/";
                // Also when it stays empty
                zip.CreateEntry(path);
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                index.Append("<li>");
                var picture = await _notebookPictureService.GetPicture(notebook);
                if (picture?.PictureBinary is { Length: > 0 } content)
                {
                    var entry = zip.CreateEntry(path + GetFileName("Notebook", GetExtension(picture.MimeType), names), CompressionLevel.NoCompression);
                    await using (var stream = await entry.OpenAsync(cancellationToken))
                        await stream.WriteAsync(content, cancellationToken);
                    data.Notebooks.First(x => x.Id == notebook.Id).Picture = entry.FullName;
                    index.Append($"<img class=\"notebook\" src=\"{GetUrl(entry.FullName)}\" alt=\"\"> ");
                }
                index.Append($"<strong>{Encode(notebook.Name)}</strong>");
                if (!string.IsNullOrWhiteSpace(notebook.Description))
                    index.Append($" <span class=\"info lines\">{Encode(notebook.Description)}</span>");
                index.Append("\n<ul>\n");

                var titles = parentTitles.Append(notebook.Name).ToArray();
                foreach (var child in notebooks.Where(x => x.ParentNotebookId == notebook.Id))
                    await ExportNotebook(child, path, names, titles);
                await ExportNotes(notebook.Id, path, names, titles);

                index.Append("</ul></li>\n");
            }

            async Task ExportNotes(string notebookId, string path, HashSet<string> names, string[] titles)
            {
                foreach (var note in notesByNotebook[notebookId])
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var fileName = GetFileName(note.Title, ".html", names);
                    notePaths[note.Id] = path + fileName;
                    data.Notes.Add(await ExportNote(zip, note, path, fileName, names, titles, cancellationToken));
                    index.Append($"<li><a href=\"{GetUrl(path + fileName)}\">{Encode(GetTitle(note))}</a></li>\n");
                }
            }
        }

        private async Task<NoteExportData.NoteData> ExportNote(ZipArchive zip, Note note, string path, string fileName, HashSet<string> names, string[] notebooks, CancellationToken cancellationToken)
        {
            var data = new NoteExportData.NoteData
            {
                Id = note.Id,
                NotebookId = note.NotebookId,
                Title = note.Title,
                Body = note.Body,
                BodyIsHtml = note.BodyIsHtml,
                Tags = note.NoteTags.ToList(),
                IsPinned = note.ShowOnHomePage,
                CreatedOnUtc = note.CreatedOnUtc,
                UpdatedOnUtc = note.UpdatedOnUtc,
                LastViewedOnUtc = note.LastViewedOn,
            };

            var html = new StringBuilder("<p class=\"info\">");
            if (notebooks.Length > 0)
                html.Append($"Notebook: {Encode(string.Join(" / ", notebooks))}<br>\n");
            if (note.NoteTags.Count > 0)
                html.Append($"Tags: {Encode(string.Join(", ", note.NoteTags))}<br>\n");
            foreach (var alert in await _noteAlertService.GetAlerts(note.Id))
            {
                data.Alerts.Add(new NoteExportData.AlertData
                {
                    Message = alert.Message,
                    Delivery = alert.Delivery.ToString(),
                    StartOnUtc = alert.StartOnUtc,
                    TimeZoneId = alert.TimeZoneId,
                    Repeat = alert.Repeat,
                    NextOnUtc = alert.NextOnUtc,
                    RangOnUtc = alert.RangOnUtc,
                });
                var details = new[] { NoteAlertTime.Describe(alert.Repeat), alert.Message }.Where(x => !string.IsNullOrEmpty(x));
                html.Append($"Alert: {Format(alert.NextOnUtc ?? alert.RangOnUtc ?? alert.StartOnUtc)}{(alert.NextOnUtc == null ? " (passed)" : "")}{string.Concat(details.Select(x => ", " + Encode(x)))}<br>\n");
            }
            html.Append($"Created: {Format(note.CreatedOnUtc)}<br>\nLast changed: {Format(note.UpdatedOnUtc)}</p>\n");
            html.Append($"<div class=\"note-body\">{NoteBody.ToHtml(note)}</div>\n");

            string imagesFolder = null;
            var imageNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var notePicture in note.NotePictures)
            {
                var picture = await _noteImageService.GetImage(note, notePicture.PictureId);
                if (picture?.PictureBinary is not { Length: > 0 } content)
                {
                    html.Append($"<p class=\"info\">The image {Encode(notePicture.TitleAttribute)} is missing.</p>\n");
                    continue;
                }

                imagesFolder ??= GetFileName(Path.GetFileNameWithoutExtension(fileName), " images", names);
                var extension = GetExtension(picture.MimeType);
                var imageName = GetFileName(RemoveExtension(notePicture.TitleAttribute), extension, imageNames, "Image");

                // Images are compressed already
                var entry = zip.CreateEntry($"{path}{imagesFolder}/{imageName}", CompressionLevel.NoCompression);
                SetTime(entry, note.UpdatedOnUtc);
                await using (var stream = await entry.OpenAsync(cancellationToken))
                    await stream.WriteAsync(content, cancellationToken);

                var description = notePicture.AltAttribute;
                data.Images.Add(new NoteExportData.ImageData
                {
                    File = entry.FullName,
                    Title = notePicture.TitleAttribute,
                    Description = description,
                });
                html.Append($"<figure><img src=\"{GetUrl($"{imagesFolder}/{imageName}")}\" alt=\"{Encode(string.IsNullOrEmpty(description) ? notePicture.TitleAttribute : description)}\">");
                html.Append($"<figcaption><strong>{Encode(notePicture.TitleAttribute)}</strong>");
                if (!string.IsNullOrEmpty(description))
                    html.Append($"<br><span class=\"lines\">{Encode(description)}</span>");
                html.Append("</figcaption></figure>\n");
            }

            string recordingsFolder = null;
            var recordingNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var info in await _noteRecordingService.GetRecordings(note.Id))
            {
                // One at a time, they can be large
                var recording = await _noteRecordingService.GetRecording(note.Id, info.Id);
                if (recording == null)
                    continue; // Removed just now
                await using var content = await _noteRecordingService.Open(recording);
                if (content == null)
                {
                    html.Append($"<p class=\"info\">The recording {Encode(recording.Title)} is missing.</p>\n");
                    continue;
                }

                recordingsFolder ??= GetFileName(Path.GetFileNameWithoutExtension(fileName), " recordings", names);
                var recordingName = GetFileName(recording.Title, GetExtension(recording.MimeType), recordingNames, "Recording");
                var entry = zip.CreateEntry($"{path}{recordingsFolder}/{recordingName}", CompressionLevel.NoCompression);
                SetTime(entry, recording.CreatedOnUtc);
                await using (var stream = await entry.OpenAsync(cancellationToken))
                    await content.CopyToAsync(stream, cancellationToken);

                data.Recordings.Add(new NoteExportData.RecordingData
                {
                    File = entry.FullName,
                    Title = recording.Title,
                    DurationSeconds = recording.DurationSeconds,
                    CreatedOnUtc = recording.CreatedOnUtc,
                });
                html.Append($"<figure><audio controls preload=\"none\" src=\"{GetUrl($"{recordingsFolder}/{recordingName}")}\"></audio>");
                html.Append($"<figcaption><strong>{Encode(recording.Title)}</strong> ({TimeSpan.FromSeconds(recording.DurationSeconds):h\\:mm\\:ss})</figcaption></figure>\n");
            }

            string filesFolder = null;
            var fileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var info in await _noteFileService.GetFiles(note.Id))
            {
                var file = await _noteFileService.GetFile(note.Id, info.Id);
                if (file == null)
                    continue;
                await using var content = await _noteFileService.Open(file);
                if (content == null)
                {
                    html.Append($"<p class=\"info\">The file {Encode(file.Name)} is missing.</p>\n");
                    continue;
                }

                filesFolder ??= GetFileName(Path.GetFileNameWithoutExtension(fileName), " files", names);
                // Something strange after the last dot stays a part of the name, where it is cleaned
                var extension = Path.GetExtension(file.Name);
                if (!Regex.IsMatch(extension, @"^\.[A-Za-z0-9]{1,10}\z"))
                    extension = "";
                var entry = zip.CreateEntry($"{path}{filesFolder}/{GetFileName(file.Name[..^extension.Length], extension, fileNames, "File")}", CompressionLevel.Fastest);
                SetTime(entry, file.CreatedOnUtc);
                await using (var stream = await entry.OpenAsync(cancellationToken))
                    await content.CopyToAsync(stream, cancellationToken);

                data.Files.Add(new NoteExportData.FileData { File = entry.FullName, Name = file.Name, CreatedOnUtc = file.CreatedOnUtc });
                html.Append($"<p>File: <a href=\"{GetUrl(entry.FullName[path.Length..])}\">{Encode(file.Name)}</a></p>\n");
            }

            await AddPage(zip, path + fileName, GetTitle(note), html.ToString(), note.UpdatedOnUtc, cancellationToken);
            return data;
        }

        private static async Task AddPage(ZipArchive zip, string path, string title, string html, DateTime updatedOnUtc, CancellationToken cancellationToken)
        {
            var page = $$"""
                <!DOCTYPE html>
                <html>
                <head>
                <meta charset="utf-8">
                <meta name="viewport" content="width=device-width, initial-scale=1">
                <title>{{Encode(title)}}</title>
                <style>
                body { font: 16px/1.5 sans-serif; max-width: 50rem; margin: 2rem auto; padding: 0 1rem; overflow-wrap: anywhere; }
                .info, figcaption { color: #666; font-size: .875rem; }
                .lines { white-space: pre-line; }
                .note-body p { margin: 0; }
                ul.checklist, .checklist ul { list-style: none; padding-left: 0; }
                ul.checklist > li, .checklist ul > li { padding-left: 1.75rem; }
                ul.checklist > li::before, .checklist ul > li::before { content: "\2610"; float: left; margin-left: -1.75rem; }
                ul.checklist > li.checked::before, .checklist ul > li.checked::before { content: "\2611"; }
                table, td, th { border-collapse: collapse; border: 1px solid #ccc; padding: .25rem .5rem; }
                .checklist li[data-due] { position: relative; padding-right: 6rem; }
                .checklist li[data-due] > :is(ul, ol) { margin-right: -6rem; }
                .checklist li[data-due]::after { content: attr(data-due); position: absolute; right: 0; top: 0; color: #666; font-size: .875rem; }
                .checklist li[data-due][data-repeat]::after { content: attr(data-due) " ↻"; }
                figure { margin: 1.5rem 0; }
                img, audio { max-width: 100%; }
                img.notebook { width: 1.5rem; height: 1.5rem; border-radius: .25rem; vertical-align: middle; }
                </style>
                </head>
                <body>
                <h1>{{Encode(title)}}</h1>
                {{html}}
                </body>
                </html>

                """;
            var entry = zip.CreateEntry(path);
            SetTime(entry, updatedOnUtc);
            await using var stream = await entry.OpenAsync(cancellationToken);
            await stream.WriteAsync(Encoding.UTF8.GetBytes(page), cancellationToken);
        }

        private static void SetTime(ZipArchiveEntry entry, DateTime utc)
        {
            // ZIP files can't have other years
            if (utc.Year is > 1980 and < 2107)
                entry.LastWriteTime = new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToLocalTime();
        }

        /// <summary>
        /// A name that every system allows, and that isn't used in the folder yet
        /// </summary>
        private static string GetFileName(string title, string extension, HashSet<string> usedNames, string defaultTitle = "Untitled")
        {
            var name = new StringBuilder();
            foreach (var rune in (title ?? "").EnumerateRunes())
            {
                // Format includes the invisible ones that change the direction of the text
                var isInvisible = Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.Format
                    or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
                var text = isInvisible ? " " : rune.IsBmp && "<>:\"/\\|?*".Contains((char)rune.Value) ? "-" : rune.ToString();
                if (name.Length + text.Length > MAX_NAME_LENGTH)
                    break;
                name.Append(text);
            }

            // No dots at the start (hidden on some systems), and none at the end (Windows removes them)
            var baseName = string.Join(' ', name.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim('.', ' ');
            if (baseName == "")
                baseName = defaultTitle;
            if (_reservedNames.Contains(baseName.Split('.')[0].Trim()))
                baseName = "_" + baseName;

            var result = baseName + extension;
            for (var i = 2; !usedNames.Add(result); i++)
                result = $"{baseName} ({i}){extension}";
            return result;
        }

        private static string RemoveExtension(string title)
        {
            // The title of an image is its file name, unless it was changed
            string[] extensions = { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
            var extension = extensions.FirstOrDefault(x => title?.EndsWith(x, StringComparison.OrdinalIgnoreCase) == true);
            return extension == null ? title : title[..^extension.Length];
        }

        private static string GetExtension(string mimeType)
        {
            return mimeType?.ToLowerInvariant() switch
            {
                "image/jpeg" or "image/jpg" or "image/pjpeg" => ".jpg",
                "image/png" => ".png",
                "image/gif" => ".gif",
                "image/webp" => ".webp",
                "image/bmp" => ".bmp",
                "audio/webm" => ".webm",
                "audio/mp4" => ".m4a",
                "audio/ogg" => ".ogg",
                _ => "",
            };
        }

        private static string GetTitle(Note note) => string.IsNullOrWhiteSpace(note.Title) ? "Untitled" : note.Title;

        private static string GetUrl(string path) => string.Join('/', path.Split('/').Select(Uri.EscapeDataString));

        private static string Encode(string text) => WebUtility.HtmlEncode(text);

        private static string Format(DateTime utc) => utc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC";

        private static string Count(int count, string name) => $"{count} {name}{(count == 1 ? "" : "s")}";
    }
}
