using ForeverNote.Core.Domain.Notes;

namespace ForeverNote.MVC.Models
{
    public class NoteCardsViewModel
    {
        public string NotebookUrlPrefix { get; set; }
        public IList<Note> Notes { get; set; }
        public string NoteWidth { get; set; } = "col-md-12";
        /// <summary>The note that is open next to the cards</summary>
        public string ActiveNoteId { get; set; }
        public bool CanPin { get; set; } = true;
    }
}
