using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Components
{
    public class CreateNotebookModalViewComponent : ViewComponent
    {

        private readonly NotebookWrapper _notebookWrapper;

        public CreateNotebookModalViewComponent(
            NotebookWrapper notebookWrapper
        )
        {
            _notebookWrapper = notebookWrapper;
        }

        public async Task<IViewComponentResult> InvokeAsync()
        {
            var model = new CreateNotebookModalViewModel
            {
                SelectedParentNotebookId = "",
                AvailableNotebooks = await _notebookWrapper.GetNotebookSelectList(),
                Title = "",
            };

            return View(model);
        }
    }
}
