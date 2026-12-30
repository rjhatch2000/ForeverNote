using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace ForeverNote.MVC.Models
{
    public class EditNotebookViewModel
    {
        public string NotebookId { get; set; } = null!;

        [DisplayName("Name")]
        public string? Name { get; set; }

        /// <summary>Null when the form has no description field, empty to remove it</summary>
        [DisplayName("Description")]
        [DisplayFormat(ConvertEmptyStringToNull = false)]
        public string? Description { get; set; }

        [DisplayName("Parent Notebook")]
        public string? ParentNotebookId { get; set; }

        /// <summary>Null to keep the one it has</summary>
        [DisplayName("Sort Order")]
        public int? DisplayOrder { get; set; }

        /// <summary>A new picture, or null to keep the one it has</summary>
        public IFormFile? Picture { get; set; }

        public bool RemovePicture { get; set; }

        /// <summary>The picture it has now, or null</summary>
        public string? PictureUrl { get; set; }

        public IList<SelectListItem> AvailableNotebooks { get; set; } = null!;
    }
}
