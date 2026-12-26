using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel;

namespace ForeverNote.MVC.Models
{
    public class CreateNoteModalViewModel
    {
        [DisplayName("Notebook")]
        public string SelectedNotebookId { get; set; }

        public IList<SelectListItem> AvailableNotebooks { get; set; }

        [DisplayName("Title")]
        public string Title { get; set; }

        [DisplayName("Note")]
        public string Body { get; set; }
    }
}
