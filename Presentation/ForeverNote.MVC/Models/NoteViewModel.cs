using ForeverNote.Core.Domain.Notebooks;
using ForeverNote.Core.Domain.Notes;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace ForeverNote.MVC.Models
{
    public class NoteViewModel
    {
        public Notebook Notebook { get; set; }
        public IList<SelectListItem> AvailableNotebooks { get; set; }
        public IList<Note> Notes { get; set; }
        public Note Note { get; set; }
        /// <summary>When the note was opened before now</summary>
        public DateTime LastViewedOn { get; set; }
        /// <summary>The tags from the form, separated by commas. Empty removes them all; null means there was no field.</summary>
        [DisplayFormat(ConvertEmptyStringToNull = false)]
        public string Tags { get; set; }
    }
}
