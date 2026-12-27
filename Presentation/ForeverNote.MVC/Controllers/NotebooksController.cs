using ForeverNote.API.Factories.Notebooks;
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
        private readonly INotebookFactory _notebookFactory;
        private readonly INotebookService _notebookService;
        private readonly INoteService _noteService;

        public NotebooksController(
            NotebookWrapper notebookWrapper,
            IHttpContextAccessor httpContextAccessor,
            INotebookFactory notebookFactory,
            INotebookService notebookService,
            INoteService noteService
        )
        {
            _notebookWrapper = notebookWrapper;
            _httpContextAccessor = httpContextAccessor;
            _notebookFactory = notebookFactory;
            _notebookService = notebookService;
            _noteService = noteService;
        }

        public async Task<IActionResult> Index()
        {
            return View(_notebookFactory.GetNotebookHierarchy(await _notebookService.GetAllNotebooks()));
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
                return RedirectToAction(nameof(Index));

            // From the top level down to the parent of this notebook
            model.ParentNotebooks = (await _notebookService.GetNotebookBreadCrumb(model.Notebook)).SkipLast(1).ToList();
            model.SubNotebookCount = (await _notebookService.GetAllNotebooksByParentNotebookId(id, includeAllLevels: true)).Count;
            model.Edit = new EditNotebookViewModel
            {
                NotebookId = id,
                Name = model.Notebook.Name,
                ParentNotebookId = model.Notebook.ParentNotebookId,
                // A notebook can't be moved into itself, or into one of the notebooks below it
                AvailableNotebooks = await _notebookWrapper.GetNotebookSelectList(ignoreNotebookId: id),
            };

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

        /// <summary>
        /// Rename and/or move a notebook
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> EditNotebook(EditNotebookViewModel model)
        {
            var notebook = await _notebookService.GetNotebookById(model.NotebookId);
            if (notebook == null)
                return RedirectToAction(nameof(Index));

            // An empty parent is the {root}. Anything that can't be a parent leaves the notebook where it is.
            var parentId = model.ParentNotebookId ?? "";
            var isValidParent = parentId == "";
            if (!isValidParent)
            {
                var parent = await _notebookService.GetNotebookById(parentId);
                isValidParent = parent != null &&
                    (await _notebookService.GetNotebookBreadCrumb(parent)).All(x => x.Id != notebook.Id);
            }
            if (isValidParent)
                notebook.ParentNotebookId = parentId;

            if (!string.IsNullOrWhiteSpace(model.Name))
                notebook.Name = model.Name.Trim();

            await _notebookService.UpdateNotebook(notebook);

            _notebookWrapper.ClearCache();

            return RedirectToAction(nameof(Notebook), new { id = notebook.Id });
        }

        /// <summary>
        /// Delete a notebook and the notebooks below it. Their notes go to the trash.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> DeleteNotebook(string notebookId)
        {
            var notebook = await _notebookService.GetNotebookById(notebookId);
            if (notebook == null)
                return RedirectToAction(nameof(Index));

            await _notebookService.DeleteNotebook(notebook);

            _notebookWrapper.ClearCache();

            return string.IsNullOrEmpty(notebook.ParentNotebookId)
                ? RedirectToAction(nameof(Index))
                : RedirectToAction(nameof(Notebook), new { id = notebook.ParentNotebookId });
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

            model.LastViewedOn = model.Note.LastViewedOn;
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

            model.LastViewedOn = model.Note.LastViewedOn;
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
