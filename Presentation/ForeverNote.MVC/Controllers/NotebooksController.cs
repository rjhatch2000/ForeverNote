using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Authentication;
using ForeverNote.Services.Notebooks;
using ForeverNote.Services.Notes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;

namespace ForeverNote.MVC.Controllers
{
    [Authorize]
    public class NotebooksController : Controller
    {
        private readonly NotebookWrapper _notebookWrapper;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly INotebookService _notebookService;
        private readonly INoteService _noteService;

        public NotebooksController(
            NotebookWrapper notebookWrapper,
            IHttpContextAccessor httpContextAccessor,
            INotebookService notebookService,
            INoteService noteService
        )
        {
            _notebookWrapper = notebookWrapper;
            _httpContextAccessor = httpContextAccessor;
            _notebookService = notebookService;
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

        [Route("{controller}/notebook/{id}")]
        public async Task<IActionResult> Notebook(string id)
        {
            //TODO: Get the setting, and do the sort, yeah?
            var model = new NotebookViewModel
            {
                Notebook = await _notebookService.GetNotebookById(id),
                Notes = await _noteService.GetNotesByNotebook(notebookId: id)
            };
            if (model.Notebook == null)
                return Redirect("/notes");

            //var notebook = await _notebookService.GetNotebookById(id);
            //var notes = await _noteService.GetNotesByNotebook(notebookId:id);
            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> CreateNotebook(CreateNotebookModalViewModel model)
        {
            await _notebookService.InsertNotebook(
                new Core.Domain.Notebooks.Notebook
                {
                    Name = model.Title,
                    ParentNotebookId = model.SelectedParentNotebookId,
                }
            );

            _notebookWrapper.ClearCache();

            // Redirect to the page we are on...
            return Redirect(_httpContextAccessor.HttpContext.Request.Headers.Referer);
        }

        [Route("pinned/{noteId}")]
        public async Task<IActionResult> PinnedNote(string noteId)
        {
            //TODO: Get the setting, and do the sort, yeah?
            var model = new NoteViewModel
            {
                Notebook = null,
                AvailableNotebooks = await _notebookWrapper.GetNotebookSelectList(),
                Notes = await _noteService.GetPinnedNotes(), //TODO: Add in settings for the order by...
                Note = await _noteService.GetNoteById(noteId: noteId),
            };

            if (model.Note == null)
                return RedirectToAction(nameof(Pinned));

            await _noteService.UpdateLastViewedAsync(model.Note);

            return View(model);
        }

        [Route("{controller}/notebook/{notebookId}/{noteId}")]
        public async Task<IActionResult> Note(string notebookId, string noteId)
        {
            //TODO: Get the setting, and do the sort, yeah?
            var model = new NoteViewModel
            {
                Notebook = await _notebookService.GetNotebookById(notebookId),
                AvailableNotebooks = await _notebookWrapper.GetNotebookSelectList(),
                Notes = await _noteService.GetNotesByNotebook(notebookId: notebookId),
                Note = await _noteService.GetNoteById(noteId: noteId),
            };

            if (model.Note == null || model.Notebook == null)
                return RedirectToAction(nameof(Notebook), new { id = notebookId});

            await _noteService.UpdateLastViewedAsync(model.Note);

            return View(model);
        }

        [Route("Pinned")]
        public async Task<IActionResult> Pinned()
        {
            //TODO: Get the setting, and do the sort, yeah?
            var notes = await _noteService.GetPinnedNotes();
            return View(notes);
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
