using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel;

namespace ForeverNote.MVC.Models
{
    public class EditNotebookViewModel
    {
        public string NotebookId { get; set; }

        [DisplayName("Name")]
        public string Name { get; set; }

        [DisplayName("Parent Notebook")]
        public string ParentNotebookId { get; set; }

        public IList<SelectListItem> AvailableNotebooks { get; set; }
    }
}
