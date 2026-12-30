using ForeverNote.Core.Domain.Notes;
using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Notebooks;
using ForeverNote.Services.Notes;
using ForeverNote.Services.Projects;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    [Authorize]
    public class NotesController : Controller
    {
        private const int MAX_IMPORT_MEGABYTES = 4096;

        private readonly NotebookWrapper _notebookWrapper;
        private readonly INotebookService _notebookService;
        private readonly INoteService _noteService;
        private readonly INoteExportService _noteExportService;
        private readonly INoteImportService _noteImportService;
        private readonly ExportedSettings _exportedSettings;
        private readonly INoteRecordingService _noteRecordingService;
        private readonly INoteFileService _noteFileService;
        private readonly NoteEditTracker _noteEditTracker;
        private readonly NoteSortSetting _noteSortSetting;
        private readonly NoteCardsFactory _noteCardsFactory;
        private readonly ProjectService _projectService;
        private readonly LinkedTasks _linkedTasks;

        public NotesController(
            NotebookWrapper notebookWrapper,
            INotebookService notebookService,
            INoteService noteService,
            INoteExportService noteExportService,
            ExportedSettings exportedSettings,
            INoteImportService noteImportService,
            INoteRecordingService noteRecordingService,
            INoteFileService noteFileService,
            NoteEditTracker noteEditTracker,
            NoteSortSetting noteSortSetting,
            NoteCardsFactory noteCardsFactory,
            ProjectService projectService,
            LinkedTasks linkedTasks
        )
        {
            _notebookWrapper = notebookWrapper;
            _notebookService = notebookService;
            _noteService = noteService;
            _noteExportService = noteExportService;
            _exportedSettings = exportedSettings;
            _noteImportService = noteImportService;
            _noteRecordingService = noteRecordingService;
            _noteFileService = noteFileService;
            _noteEditTracker = noteEditTracker;
            _noteSortSetting = noteSortSetting;
            _noteCardsFactory = noteCardsFactory;
            _projectService = projectService;
            _linkedTasks = linkedTasks;
        }

        public async Task<IActionResult> Index()
        {
            return View(await _noteCardsFactory.Get(NoteListKind.All));
        }

        /// <summary>
        /// The next notes of a list, for note-list.js
        /// </summary>
        /// <param name="value">See <see cref="NoteListKind"/></param>
        /// <param name="activeNoteId">The note that is open next to the list, if there is one</param>
        /// <param name="loadedIds">The ids of the notes that the page has already, separated by commas</param>
        [HttpPost]
        public async Task<IActionResult> More(NoteListKind kind, string? value, string? activeNoteId, string? loadedIds)
        {
            if (!ModelState.IsValid)
                return BadRequest();

            var ids = (loadedIds ?? "").Split(',');
            return kind == NoteListKind.Search
                ? PartialView("_SearchResults", await GetSearchResults(value, ids))
                : PartialView("_NoteCards", await _noteCardsFactory.Get(kind, value, activeNoteId, ids));
        }

        /// <summary>
        /// Changes the order of all note lists, except Recent and Home
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> SetSort(eNoteOrderBy orderBy)
        {
            // Something else can't be bound, and would be the first one
            if (ModelState.IsValid)
                await _noteSortSetting.Set(orderBy);

            return Redirect(GetReferrerPath());
        }

        [Route("Recent")]
        public async Task<IActionResult> Recent()
        {
            return View(await _noteCardsFactory.Get(NoteListKind.Recent));
        }

        [HttpGet]
        [Route("Search")]
        public async Task<IActionResult> Search(string q)
        {
            var model = await GetSearchResults(q);
            if (model.Terms.Count > 0)
            {
                model.Notebooks = (await _notebookWrapper.GetNotebooks())
                    .Where(x => model.Terms.All(term => Contains(x.Name, term) || Contains(x.Description, term)))
                    .OrderBy(x => model.NotebookPaths[x.Id], StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
                model.Projects = await _projectService.SearchProjects(model.Terms);
                model.Tasks = await _projectService.SearchTasks(model.Terms);
            }
            return View(model);

            static bool Contains(string text, string term) => text?.Contains(term, StringComparison.OrdinalIgnoreCase) == true;
        }

        private async Task<NoteSearchViewModel> GetSearchResults(string? q, IEnumerable<string>? loadedIds = null)
        {
            var terms = NoteSearchTerms.Parse(q);
            var page = await _noteService.GetPage(new NoteList(NoteListKind.Search, q), loadedIds);
            var noteIds = page.Notes.Select(x => x.Id).ToList();
            return new NoteSearchViewModel
            {
                Search = q,
                Terms = terms,
                Notes = page.Notes,
                Total = page.Total,
                More = page.HasMore ? new MoreNotesViewModel(NoteListKind.Search, q) : null,
                Recordings = (await _noteRecordingService.Search(noteIds, terms)).ToLookup(x => x.NoteId, x => x.Title),
                Files = (await _noteFileService.Search(noteIds, terms)).ToLookup(x => x.NoteId, x => x.Name),
                NotebookPaths = await _notebookWrapper.GetPathNames(),
            };
        }

        /// <summary>
        /// Downloads all notes and tasks as files that can be read without the app
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> Export()
        {
            // Not in memory, because of the images. Finished before it is sent, so a download is never half an export.
            var file = new FileStream(
                Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
                bufferSize: 81920, FileOptions.Asynchronous | FileOptions.DeleteOnClose);
            try
            {
                await _noteExportService.Export(file, await _exportedSettings.Get(), HttpContext.RequestAborted);
                file.Position = 0;
            }
            catch
            {
                await file.DisposeAsync();
                throw;
            }

            Response.Headers.CacheControl = "no-store";
            return File(file, "application/zip", $"ForeverNote {DateTime.Now:yyyy-MM-dd}.zip");
        }

        [HttpGet]
        public IActionResult Import()
        {
            return View(new NoteImportViewModel { MaxMegabytes = MAX_IMPORT_MEGABYTES });
        }

        /// <summary>
        /// Adds what is in an export and not in the app
        /// </summary>
        [HttpPost]
        [RequestSizeLimit((MAX_IMPORT_MEGABYTES + 1) * 1024L * 1024)]
        [RequestFormLimits(MultipartBodyLengthLimit = (MAX_IMPORT_MEGABYTES + 1) * 1024L * 1024)]
        public async Task<IActionResult> Import(IFormFile file, bool withSettings)
        {
            var model = new NoteImportViewModel { MaxMegabytes = MAX_IMPORT_MEGABYTES, WithSettings = withSettings };
            if (file == null || file.Length == 0)
            {
                model.Error = "Choose the ZIP file of an export.";
                return View(model);
            }

            try
            {
                await using var content = file.OpenReadStream();
                model.Result = await _noteImportService.Import(content, HttpContext.RequestAborted);
                if (withSettings && model.Result.Settings != null)
                    await _exportedSettings.Set(model.Result.Settings, model.Result.ExportedOnUtc);
            }
            catch (NoteImportException exception)
            {
                model.Error = exception.Message;
            }
            _notebookWrapper.ClearCache();

            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> CreateNoteFromModal(CreateNoteModalViewModel model)
        {
            var note = new Note
            {
                NotebookId = model.SelectedNotebookId,
                Title = model.Title,
                Body = model.Body,
            };
            await _noteService.SetTags(note, model.Tags);
            await _noteService.InsertNoteAsync(note);

            _notebookWrapper.ClearCache();

            // Redirect to the page we are on...
            return Redirect($"/notes/note/{note.Id}");
        }

        /// <summary>
        /// Makes a note in the Inbox, and note-recordings.js starts to record on its page
        /// </summary>
        /// <param name="title">From the browser, which knows what time it is there</param>
        [HttpPost]
        public async Task<IActionResult> CreateVoiceNote(string title)
        {
            var note = new Note { Title = string.IsNullOrWhiteSpace(title) ? "Voice note" : title.Trim() };
            await _noteService.InsertNoteAsync(note);

            _notebookWrapper.ClearCache();

            return Redirect($"/notes/note/{note.Id}#record");
        }

        [Route("{controller}/Note/{noteId}")]
        public async Task<IActionResult> Note(string noteId)
        {
            var note = await GetNoteToChange(noteId);
            if (note == null)
                return RedirectToAction(nameof(Index));

            var lastViewedOn = note.LastViewedOn;
            await _noteService.UpdateLastViewedAsync(note);

            var model = new NoteViewModel
            {
                Notebook = null,
                AvailableNotebooks = await _notebookWrapper.GetNoteNotebookSelectList(note.NotebookId),
                Note = note,
                NotebookPath = await _notebookWrapper.GetPath(note.NotebookId),
                LastViewedOn = lastViewedOn,
            };

            return View(model);
        }

        /// <summary>
        /// Saves the form, for browsers without scripts
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> Save(NoteViewModel model)
        {
            using var _ = await _noteEditTracker.Lock(model.Note.Id);

            var note = await GetNoteToChange(model.Note.Id);
            if (note == null)
                return RedirectToAction(nameof(Index));

            var isMoved = await Save(note, model);

            // Redirect to the page we are on...
            return Redirect(GetNotePath(note, isMoved));
        }

        /// <summary>
        /// Saves the form while the page stays open
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> AutoSave(NoteViewModel model)
        {
            using var _ = await _noteEditTracker.Lock(model.Note.Id);

            var note = await GetNoteToChange(model.Note.Id);
            if (note == null)
                return NotFound();

            var isMoved = false;
            if (!_noteEditTracker.IsOutdated(note, model.EditorId, model.SaveNumber))
            {
                if (_noteEditTracker.IsChangedElsewhere(note, model.Version, model.EditorId))
                    return Conflict(new { version = NoteEditTracker.GetVersion(note) });

                isMoved = await Save(note, model);
                note = await GetNoteToChange(note.Id);
                if (note == null)
                    return NotFound();
                _noteEditTracker.Saved(note, model.EditorId, model.SaveNumber);
            }

            return Json(new
            {
                version = NoteEditTracker.GetVersion(note),
                title = note.Title ?? "",
                shortBody = note.ShortBody,
                updatedOn = DateTime.SpecifyKind(note.UpdatedOnUtc, DateTimeKind.Utc).ToString("O"),
                tags = note.NoteTags.Select(x => new { name = x, url = Url.Action(nameof(TagsController.Notes), "Tags", new { tag = x }) }),
                pinnedCount = await _noteService.GetPinnedNoteCountAsync(),
                taskCount = await _noteService.GetOpenTaskCountAsync(),
                path = GetNotePath(note, isMoved),
            });
        }

        private async Task<bool> Save(Note note, NoteViewModel model)
        {
            //TODO: Fill out the remaining fields as we add to the list
            note.Title = model.Note.Title;
            note.Body = model.Note.Body;
            note.BodyIsHtml = model.Note.BodyIsHtml;
            note.ShowOnHomePage = model.Note.ShowOnHomePage;

            // Null when the form has no tags field
            if (model.Tags != null)
                await _noteService.SetTags(note, model.Tags);

            // Without a notebook, or when it is gone, the note goes to the Inbox. Another one that doesn't exist changes nothing.
            var notebookId = model.Note.NotebookId ?? "";
            if (notebookId == "" || await _notebookService.GetNotebookById(notebookId) == null)
            {
                notebookId = notebookId == "" || notebookId == note.NotebookId
                    ? (await _notebookService.GetOrCreateInbox()).Id
                    : note.NotebookId;
            }
            var isMoved = notebookId != note.NotebookId;
            if (isMoved)
                note.NotebookId = notebookId;

            _ = await _linkedTasks.Correct(note);
            await _noteService.UpdateNoteAsync(note);

            _notebookWrapper.ClearCache();

            return isMoved;
        }

        /// <summary>
        /// Pins or unpins a note from its card
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> SetPinned(string noteId, bool isPinned)
        {
            using var _ = await _noteEditTracker.Lock(noteId);

            var note = await GetNoteToChange(noteId);
            if (note == null)
                return NotFound();

            await _noteService.SetPinnedAsync(note, isPinned);

            return Json(new { pinnedCount = await _noteService.GetPinnedNoteCountAsync() });
        }

        [HttpPost]
        public async Task<IActionResult> Delete(NoteViewModel model)
        {
            using var _ = await _noteEditTracker.Lock(model.Note.Id);

            var note = await GetNoteToChange(model.Note.Id);
            if (note == null)
                return RedirectToAction(nameof(Index));

            // Moves it to the trash
            note.IsDeleted = true;
            await _noteService.UpdateNoteAsync(note);

            _notebookWrapper.ClearCache();

            // The note's own page is gone now, so go to its notebook
            var referrer = GetReferrerPath();
            if (referrer.StartsWith("/notes/note/", StringComparison.OrdinalIgnoreCase))
                return Redirect(string.IsNullOrEmpty(note.NotebookId) ? "/notes" : $"/notebooks/notebook/{note.NotebookId}");

            // The pages of notebooks and pinned notes show their list when the note isn't there
            return Redirect(referrer);
        }

        // Not from the cache: other requests use that same object, and may have an old copy of it
        private async Task<Note?> GetNoteToChange(string noteId)
        {
            var note = await _noteService.GetNoteById(noteId, fromDB: true);
            return note?.IsDeleted == false ? note : null;
        }

        private string GetNotePath(Note note, bool isMoved)
        {
            // The page we are on may be the note inside its old notebook
            var referrer = GetReferrerPath();
            if (isMoved && referrer.StartsWith("/notebooks/", StringComparison.OrdinalIgnoreCase))
                return string.IsNullOrEmpty(note.NotebookId) ? $"/notes/note/{note.Id}" : $"/notebooks/notebook/{note.NotebookId}/{note.Id}";

            return referrer;
        }

        private string GetReferrerPath()
        {
            return Uri.TryCreate(Request.Headers.Referer, UriKind.Absolute, out var referrer) && referrer.Host == Request.Host.Host
                ? referrer.PathAndQuery
                : "/notes";
        }
    }
}
