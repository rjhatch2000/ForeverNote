using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Components
{
    public class CreateNoteModalViewComponent : ViewComponent
    {

        private readonly NotebookWrapper _notebookWrapper;

        public CreateNoteModalViewComponent(
            NotebookWrapper notebookWrapper
        )
        {
            _notebookWrapper = notebookWrapper;
        }

        public async Task<IViewComponentResult> InvokeAsync()
        {
            var model = new CreateNoteModalViewModel
            {
                SelectedNotebookId = "",
                AvailableNotebooks = await _notebookWrapper.GetNoteNotebookSelectList(""),
                Title = "",
                Body = "",
            };

            return View(model);
        }
    }
}
