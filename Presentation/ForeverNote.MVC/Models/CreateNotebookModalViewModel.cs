using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel;

namespace ForeverNote.MVC.Models
{
    public class CreateNotebookModalViewModel
    {
        [DisplayName("Parent Notebook")]
        public string? SelectedParentNotebookId { get; set; }

        public IList<SelectListItem> AvailableNotebooks { get; set; } = null!;

        [DisplayName("Title")]
        public string? Title { get; set; }

        [DisplayName("Description")]
        public string? Description { get; set; }

        /// <summary>Null for the default</summary>
        public int? DisplayOrder { get; set; }

        public IFormFile? Picture { get; set; }
    }
}
