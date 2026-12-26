using ForeverNote.Core.Domain.Notebooks;
using ForeverNote.Core.Domain.Notes;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ForeverNote.MVC.Models
{
    public class NoteViewModel
    {
        public Notebook Notebook { get; set; }
        public IList<SelectListItem> AvailableNotebooks { get; set; }
        public IList<Note> Notes { get; set; }
        public Note Note { get; set; }
    }
}
