using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Notes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    [Authorize]
    public class NotesController : Controller
    {
        private readonly NotebookWrapper _notebookWrapper;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly INoteService _noteService;

        public NotesController(
            NotebookWrapper notebookWrapper,
            IHttpContextAccessor httpContextAccessor,
            INoteService noteService
        )
        {
            _notebookWrapper = notebookWrapper;
            _httpContextAccessor = httpContextAccessor;
            _noteService = noteService;
        }

        public async Task<IActionResult> Index()
        {
            //TODO: Need a way to set this via attributes... default should be everything requires login, but there could be an "AllowAnonymous" attribute either on the method or the class...
            //var user = await _authenticationService.GetAuthenticatedUser();
            //if (user == null || !user.Active)
            //    return Redirect("/login");

            return View();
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
            await _noteService.InsertNoteAsync(note);

            _notebookWrapper.ClearCache();

            // Redirect to the page we are on...
            return Redirect($"/notes/note/{note.Id}");
        }

        [Route("{controller}/Note/{noteId}")]
        public async Task<IActionResult> Note(string noteId)
        {
            var model = new NoteViewModel
            {
                Notebook = null,
                AvailableNotebooks = await _notebookWrapper.GetNotebookSelectList(),
                Notes = null,
                Note = await _noteService.GetNoteById(noteId: noteId),
            };

            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> Save(NoteViewModel model)
        {
            var note = await _noteService.GetNoteById(model.Note.Id);

            //TODO: Fill out the remaining fields as we add to the list
            note.Title = model.Note.Title;
            note.Body = model.Note.Body;
            note.ShowOnHomePage = model.Note.ShowOnHomePage;

            await _noteService.UpdateNoteAsync(note);

            _notebookWrapper.ClearCache();

            // Redirect to the page we are on...
            return Redirect(_httpContextAccessor.HttpContext.Request.Headers.Referer);
        }

        [HttpPost]
        public async Task<IActionResult> Delete(NoteViewModel model)
        {
            var note = await _noteService.GetNoteById(model.Note.Id);
            note.IsDeleted = true;

            //TODO: Get the notebook
            var notebookId = note.NotebookId;

            //TODO: Need a soft delete...
            await _noteService.UpdateNoteAsync(note);

            _notebookWrapper.ClearCache();

            //TODO: Where do we go if we delete a note? How will we know the parent?
            // Redirect to the page we are on...
            var referrer = _httpContextAccessor.HttpContext.Request.Headers.Referer.ToString();
            if (referrer.ToLower().Contains("/notes/note/"))
                return Redirect($"/notebooks/notebook/{notebookId}");

            //TODO: When redirecting, after a soft delete, I think it will still pull the note...
            return Redirect(referrer);
        }
    }
}
