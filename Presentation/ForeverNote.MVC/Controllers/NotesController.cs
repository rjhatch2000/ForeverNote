using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Notebooks;
using ForeverNote.Services.Notes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    [Authorize]
    public class NotesController : Controller
    {
        private readonly NotebookWrapper _notebookWrapper;
        private readonly INotebookService _notebookService;
        private readonly INoteService _noteService;

        public NotesController(
            NotebookWrapper notebookWrapper,
            INotebookService notebookService,
            INoteService noteService
        )
        {
            _notebookWrapper = notebookWrapper;
            _notebookService = notebookService;
            _noteService = noteService;
        }

        public async Task<IActionResult> Index()
        {
            return View(await _noteService.GetAllNotes());
        }

        [Route("Recent")]
        public async Task<IActionResult> Recent()
        {
            return View(await _noteService.GetRecentNotes());
        }

        [HttpGet]
        [Route("Search")]
        public async Task<IActionResult> Search(string q)
        {
            var terms = NoteSearchTerms.Parse(q);
            return View(new NoteSearchViewModel
            {
                Search = q,
                Terms = terms,
                Notes = await _noteService.SearchNotes(terms),
                NotebookNames = (await _notebookWrapper.GetNotebooks()).ToDictionary(x => x.Id, x => x.Name),
            });
        }

        [HttpPost]
        public async Task<IActionResult> CreateNoteFromModal(CreateNoteModalViewModel model)
        {
            var note = new Core.Domain.Notes.Note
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

        [Route("{controller}/Note/{noteId}")]
        public async Task<IActionResult> Note(string noteId)
        {
            var note = await _noteService.GetNoteById(noteId: noteId);
            if (note == null)
                return RedirectToAction(nameof(Index));

            var lastViewedOn = note.LastViewedOn;
            await _noteService.UpdateLastViewedAsync(note);

            var model = new NoteViewModel
            {
                Notebook = null,
                AvailableNotebooks = await _notebookWrapper.GetNotebookSelectList(),
                Notes = null,
                Note = note,
                LastViewedOn = lastViewedOn,
            };

            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> Save(NoteViewModel model)
        {
            var note = await _noteService.GetNoteById(model.Note.Id);
            if (note == null)
                return RedirectToAction(nameof(Index));

            //TODO: Fill out the remaining fields as we add to the list
            note.Title = model.Note.Title;
            note.Body = model.Note.Body;
            note.ShowOnHomePage = model.Note.ShowOnHomePage;

            // Null when the form has no tags field
            if (model.Tags != null)
                await _noteService.SetTags(note, model.Tags);

            // An empty notebook is the {root}
            var notebookId = model.Note.NotebookId ?? "";
            var isMoved = notebookId != (note.NotebookId ?? "") &&
                (notebookId == "" || await _notebookService.GetNotebookById(notebookId) != null);
            if (isMoved)
                note.NotebookId = notebookId;

            await _noteService.UpdateNoteAsync(note);

            _notebookWrapper.ClearCache();

            // The page we are on may be the note inside its old notebook
            var referrer = GetReferrerPath();
            if (isMoved && referrer.StartsWith("/notebooks/", StringComparison.OrdinalIgnoreCase))
                return Redirect(notebookId == "" ? $"/notes/note/{note.Id}" : $"/notebooks/notebook/{notebookId}/{note.Id}");

            // Redirect to the page we are on...
            return Redirect(referrer);
        }

        [HttpPost]
        public async Task<IActionResult> Delete(NoteViewModel model)
        {
            var note = await _noteService.GetNoteById(model.Note.Id);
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

        private string GetReferrerPath()
        {
            return Uri.TryCreate(Request.Headers.Referer, UriKind.Absolute, out var referrer) && referrer.Host == Request.Host.Host
                ? referrer.PathAndQuery
                : "/notes";
        }
    }
}
