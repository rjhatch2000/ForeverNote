using ForeverNote.API.Factories.Notebooks;
using ForeverNote.Core.Domain.Common;
using ForeverNote.Core.Models.Extensions;
using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Authentication;
using ForeverNote.Services.Notebooks;
using ForeverNote.Services.Notes;
using ForeverNote.Services.Projects;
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
        private readonly INotebookPictureService _notebookPictureService;
        private readonly INoteService _noteService;
        private readonly NoteCardsFactory _noteCardsFactory;
        private readonly NoteAppSettings _noteAppSettings;
        private readonly ProjectService _projectService;

        public NotebooksController(
            NotebookWrapper notebookWrapper,
            IHttpContextAccessor httpContextAccessor,
            INotebookFactory notebookFactory,
            INotebookService notebookService,
            INotebookPictureService notebookPictureService,
            INoteService noteService,
            NoteCardsFactory noteCardsFactory,
            NoteAppSettings noteAppSettings,
            ProjectService projectService
        )
        {
            _notebookWrapper = notebookWrapper;
            _httpContextAccessor = httpContextAccessor;
            _notebookFactory = notebookFactory;
            _notebookService = notebookService;
            _notebookPictureService = notebookPictureService;
            _noteService = noteService;
            _noteCardsFactory = noteCardsFactory;
            _noteAppSettings = noteAppSettings;
            _projectService = projectService;
        }

        public async Task<IActionResult> Index()
        {
            return View(_notebookFactory.GetNotebookHierarchy(await _notebookService.GetAllNotebooks()));
        }

        [Route("{controller}/notebook/{id}")]
        public async Task<IActionResult> Notebook(string id)
        {
            var model = new NotebookViewModel
            {
                Notebook = await _notebookService.GetNotebookById(id),
                Cards = await _noteCardsFactory.Get(NoteListKind.Notebook, id)
            };
            if (model.Notebook == null)
                return RedirectToAction(nameof(Index));

            // From the top level down to the parent of this notebook
            model.ParentNotebooks = (await _notebookService.GetNotebookBreadCrumb(model.Notebook)).SkipLast(1).ToList();
            model.Projects = (await _projectService.GetProjects()).Where(x => x.NotebookId == id).ToList();
            model.Edit = await GetEditModel(model.Notebook);
            var subNotebooks = await _notebookService.GetAllNotebooksByParentNotebookId(id, includeAllLevels: true);
            model.Delete = new DeleteNotebookViewModel
            {
                NotebookId = id,
                Name = model.Notebook.Name,
                // Also the ones that the page may leave out
                NoteCount = _noteService.GetNotebookNoteCount(id, isRecursive: true),
                SubNotebookCount = subNotebooks.Count,
                HasInbox = subNotebooks.Append(model.Notebook).Any(x => x.IsInbox),
                // Without the {root}
                AvailableNotebooks = model.Edit.AvailableNotebooks.Where(x => x.Value != "").ToList(),
            };

            return View(model);
        }

        [HttpPost]
        [RequestSizeLimit((SettingsViewModel.MAX_IMAGE_MEGABYTES + 1) * 1024 * 1024)]
        public async Task<IActionResult> CreateNotebook(CreateNotebookModalViewModel model)
        {
            var notebook = new Core.Domain.Notebooks.Notebook
            {
                Name = model.Title,
                Description = model.Description?.Trim(),
                ParentNotebookId = model.SelectedParentNotebookId,
                DisplayOrder = model.DisplayOrder ?? Core.Domain.Notebooks.Notebook.DEFAULT_DISPLAY_ORDER,
            };
            await _notebookService.InsertNotebook(notebook);
            await SetPicture(notebook, model.Picture);

            _notebookWrapper.ClearCache();

            // Redirect to the page we are on...
            return Redirect(_httpContextAccessor.HttpContext.Request.Headers.Referer);
        }

        private async Task<EditNotebookViewModel> GetEditModel(Core.Domain.Notebooks.Notebook notebook)
        {
            return new EditNotebookViewModel
            {
                NotebookId = notebook.Id,
                Name = notebook.Name,
                Description = notebook.Description,
                ParentNotebookId = notebook.ParentNotebookId,
                DisplayOrder = notebook.DisplayOrder,
                PictureUrl = notebook.GetPictureUrl(),
                // A notebook can't be moved into itself, or into one of the notebooks below it
                AvailableNotebooks = await _notebookWrapper.GetNotebookSelectList(ignoreNotebookId: notebook.Id),
            };
        }

        /// <summary>
        /// The window to edit a notebook, for the menu
        /// </summary>
        [HttpGet]
        [ResponseCache(NoStore = true)]
        public async Task<IActionResult> EditNotebook(string id)
        {
            var notebook = await _notebookService.GetNotebookById(id);
            return notebook == null
                ? NotFound()
                : PartialView("_EditNotebookModal", await GetEditModel(notebook));
        }

        /// <summary>
        /// Shows what is wrong on the next page when the file can't be used. The rest of the form is saved anyway.
        /// </summary>
        private async Task SetPicture(Core.Domain.Notebooks.Notebook notebook, IFormFile file)
        {
            if (file == null)
                return;

            if (file.Length > _noteAppSettings.MaxImageMegabytes * 1024L * 1024)
            {
                TempData["NotebookError"] = $"The notebook was saved without the new picture: the file is larger than {_noteAppSettings.MaxImageMegabytes} MB.";
                return;
            }

            using var content = new MemoryStream((int)file.Length);
            await file.CopyToAsync(content);
            if (!await _notebookPictureService.SetPicture(notebook, content.ToArray()))
                TempData["NotebookError"] = "The notebook was saved without the new picture: the file isn't an image that can be used. Choose a JPEG, PNG, GIF or WebP image.";
        }

        [HttpGet]
        [Route("{controller}/picture/{notebookId}/{pictureId}")]
        public async Task<IActionResult> Picture(string notebookId, string pictureId)
        {
            var notebook = await _notebookService.GetNotebookById(notebookId);
            if (notebook == null || notebook.PictureId != pictureId)
                return NotFound();

            // The browser has to ask every time, so it doesn't show pictures after signing out. The menu is on every page,
            // so the answer comes without reading the picture: another one has another id.
            Response.Headers.CacheControl = "private, no-cache";
            Response.Headers.XContentTypeOptions = "nosniff";
            var tag = $"\"{pictureId}\"";
            Response.Headers.ETag = tag;
            if (Request.Headers.IfNoneMatch == tag)
                return StatusCode(StatusCodes.Status304NotModified);

            var picture = await _notebookPictureService.GetPicture(notebook);
            if (picture?.PictureBinary == null)
                return NotFound();
            return File(picture.PictureBinary, picture.MimeType);
        }

        /// <summary>
        /// Rename, describe and/or move a notebook
        /// </summary>
        [HttpPost]
        [RequestSizeLimit((SettingsViewModel.MAX_IMAGE_MEGABYTES + 1) * 1024 * 1024)]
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

            if (model.Description != null)
                notebook.Description = model.Description.Trim();

            notebook.DisplayOrder = model.DisplayOrder ?? notebook.DisplayOrder;

            await _notebookService.UpdateNotebook(notebook);
            if (model.RemovePicture && model.Picture == null)
                await _notebookPictureService.RemovePicture(notebook);
            await SetPicture(notebook, model.Picture);

            _notebookWrapper.ClearCache();

            // Back to the page it was edited on, which can be any page with the menu
            return Uri.TryCreate(Request.Headers.Referer, UriKind.Absolute, out var referrer) && referrer.Authority == Request.Host.Value
                ? Redirect(referrer.AbsoluteUri)
                : RedirectToAction(nameof(Notebook), new { id = notebook.Id });
        }

        /// <summary>
        /// Remembers whether the menu shows the notebooks below this one
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> SetExpanded(string notebookId, bool isExpanded)
        {
            if (await _notebookService.GetNotebookById(notebookId) == null)
                return NotFound();

            await _notebookService.SetNavigationExpanded(notebookId, isExpanded);

            _notebookWrapper.ClearCache();

            return NoContent();
        }

        /// <summary>
        /// Moves a notebook one place up or down in the menu, between the ones with the same parent
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> MoveNotebook(string notebookId, bool isUp)
        {
            if (await _notebookService.GetNotebookById(notebookId) == null)
                return NotFound();

            await _notebookService.MoveNotebook(notebookId, isUp);

            _notebookWrapper.ClearCache();

            return NoContent();
        }

        /// <summary>
        /// Delete a notebook and the notebooks below it. Their notes go to the trash, to another notebook, or are deleted too.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> DeleteNotebook(DeleteNotebookViewModel model)
        {
            var notebook = await _notebookService.GetNotebookById(model.NotebookId);
            if (notebook == null)
                return RedirectToAction(nameof(Index));

            // Without a clear choice, or with a notebook that is gone or will be, nothing is deleted
            var isMove = model.Notes == DeletedNotebookNotes.Move;
            var newNotebook = isMove ? await _notebookService.GetNotebookById(model.NewNotebookId) : null;
            if (ModelState[nameof(model.Notes)]?.Errors.Count > 0 || !Enum.IsDefined(model.Notes) ||
                isMove && (newNotebook == null || (await _notebookService.GetNotebookBreadCrumb(newNotebook)).Any(x => x.Id == notebook.Id)))
            {
                return RedirectToAction(nameof(Notebook), new { id = notebook.Id });
            }

            await _notebookService.DeleteNotebook(
                notebook,
                permanentlyDeleteNotes: model.Notes == DeletedNotebookNotes.Delete,
                newNotebookId: newNotebook?.Id
            );

            _notebookWrapper.ClearCache();

            if (isMove)
                return RedirectToAction(nameof(Notebook), new { id = newNotebook.Id });

            return string.IsNullOrEmpty(notebook.ParentNotebookId)
                ? RedirectToAction(nameof(Index))
                : RedirectToAction(nameof(Notebook), new { id = notebook.ParentNotebookId });
        }

        [Route("pinned/{noteId}")]
        public async Task<IActionResult> PinnedNote(string noteId)
        {
            var model = new NoteViewModel
            {
                Notebook = null,
                Cards = await _noteCardsFactory.Get(NoteListKind.Pinned, activeNoteId: noteId),
                // Not from the cache: the editor has to start with what is stored
                Note = await _noteService.GetNoteById(noteId, fromDB: true),
            };

            if (model.Note is not { IsDeleted: false })
                return RedirectToAction(nameof(Pinned));

            model.AvailableNotebooks = await _notebookWrapper.GetNoteNotebookSelectList(model.Note.NotebookId);
            model.NotebookPath = await _notebookWrapper.GetPath(model.Note.NotebookId);
            model.LastViewedOn = model.Note.LastViewedOn;
            await _noteService.UpdateLastViewedAsync(model.Note);

            return View(model);
        }

        [Route("{controller}/notebook/{notebookId}/{noteId}")]
        public async Task<IActionResult> Note(string notebookId, string noteId)
        {
            var model = new NoteViewModel
            {
                Notebook = await _notebookService.GetNotebookById(notebookId),
                Cards = await _noteCardsFactory.Get(NoteListKind.Notebook, notebookId, activeNoteId: noteId),
                // Not from the cache: the editor has to start with what is stored
                Note = await _noteService.GetNoteById(noteId, fromDB: true),
            };

            if (model.Note is not { IsDeleted: false } || model.Notebook == null)
                return RedirectToAction(nameof(Notebook), new { id = notebookId});

            model.AvailableNotebooks = await _notebookWrapper.GetNoteNotebookSelectList(model.Note.NotebookId);
            model.NotebookPath = await _notebookWrapper.GetPath(model.Note.NotebookId);
            model.LastViewedOn = model.Note.LastViewedOn;
            await _noteService.UpdateLastViewedAsync(model.Note);

            return View(model);
        }

        [Route("Pinned")]
        public async Task<IActionResult> Pinned()
        {
            return View(await _noteCardsFactory.Get(NoteListKind.Pinned));
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
