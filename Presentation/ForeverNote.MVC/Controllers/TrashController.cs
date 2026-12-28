using ForeverNote.Core.Domain.Notes;
using ForeverNote.MVC.Factories;
using ForeverNote.Services.Notebooks;
using ForeverNote.Services.Notes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    [Authorize]
    [Route("Trash")]
    public class TrashController : Controller
    {
        private readonly NotebookWrapper _notebookWrapper;
        private readonly INotebookService _notebookService;
        private readonly INoteService _noteService;
        private readonly ITrashService _trashService;
        private readonly NoteCardsFactory _noteCardsFactory;

        public TrashController(
            NotebookWrapper notebookWrapper,
            INotebookService notebookService,
            INoteService noteService,
            ITrashService trashService,
            NoteCardsFactory noteCardsFactory
        )
        {
            _notebookWrapper = notebookWrapper;
            _notebookService = notebookService;
            _noteService = noteService;
            _trashService = trashService;
            _noteCardsFactory = noteCardsFactory;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            return View(await _noteCardsFactory.Get(NoteListKind.Trash));
        }

        [HttpGet("{noteId}")]
        public async Task<IActionResult> Note(string noteId)
        {
            var note = await GetDeletedNote(noteId);
            return note == null ? RedirectToAction(nameof(Index)) : View(note);
        }

        [HttpPost("Restore")]
        public async Task<IActionResult> Restore(string noteId)
        {
            var note = await GetDeletedNote(noteId);
            if (note == null)
                return RedirectToAction(nameof(Index));

            note.IsDeleted = false;
            // The notebook may have been deleted in the meantime
            if (string.IsNullOrEmpty(note.NotebookId) || await _notebookService.GetNotebookById(note.NotebookId) == null)
                note.NotebookId = (await _notebookService.GetOrCreateInbox()).Id;
            await _noteService.UpdateNoteAsync(note);

            _notebookWrapper.ClearCache();

            return Redirect($"/notes/note/{note.Id}");
        }

        [HttpPost("DeleteForever")]
        public async Task<IActionResult> DeleteForever(string noteId)
        {
            var note = await GetDeletedNote(noteId);
            if (note != null)
                await _noteService.DeleteNote(note);

            return RedirectToAction(nameof(Index));
        }

        [HttpPost("Empty")]
        public async Task<IActionResult> Empty()
        {
            foreach (var note in await _trashService.GetNotes())
                await _noteService.DeleteNote(note);

            return RedirectToAction(nameof(Index));
        }

        private async Task<Note> GetDeletedNote(string noteId)
        {
            var note = await _noteService.GetNoteById(noteId, isDeleted: true);
            return note?.IsDeleted == true ? note : null;
        }
    }
}
