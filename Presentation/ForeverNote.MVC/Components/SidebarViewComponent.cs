using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Notebooks;
using ForeverNote.Services.Notes;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Components
{
    public class SidebarViewComponent : ViewComponent
    {

        private readonly INoteService _noteService;
        private readonly INotebookService _notebookService;
        private readonly NotebookWrapper _notebookWrapper;
        private readonly ITrashService _trashService;

        public SidebarViewComponent(
            INoteService noteService,
            INotebookService notebookService,
            NotebookWrapper notebookWrapper,
            ITrashService trashService
        )
        {
            _noteService = noteService;
            _notebookService = notebookService;
            _notebookWrapper = notebookWrapper;
            _trashService = trashService;
        }

        public async Task<IViewComponentResult> InvokeAsync()
        {
            var model = new SidebarNavigationViewModel
            {
                //TODO: Need to populate the model count(s)
                PinnedCount = await _noteService.GetPinnedNoteCountAsync(),
                NotesCount = _noteService.GetNotebookNoteCount(notebookId: "", isRecursive: true),
                NotebookHierarchy = await _notebookWrapper.GetNotebookHierarchy(),
                TrashCount = await _trashService.GetNoteCount()
            };

            return View(model);
        }
    }
}
