using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel;

namespace ForeverNote.MVC.Models
{
    public class CreateNoteModalViewModel
    {
        [DisplayName("Notebook")]
        public string? SelectedNotebookId { get; set; }

        public IList<SelectListItem> AvailableNotebooks { get; set; } = null!;

        [DisplayName("Title")]
        public string? Title { get; set; }

        [DisplayName("Note")]
        public string? Body { get; set; }

        [DisplayName("Tags (separated by commas)")]
        public string? Tags { get; set; }
    }
}
