using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel;

namespace ForeverNote.MVC.Models
{
    public class CreateNotebookModalViewModel
    {
        [DisplayName("Parent Notebook")]
        public string SelectedParentNotebookId { get; set; }

        public IList<SelectListItem> AvailableNotebooks { get; set; }

        [DisplayName("Title")]
        public string Title { get; set; }

        [DisplayName("Description")]
        public string Description { get; set; }

        public IFormFile Picture { get; set; }
    }
}
