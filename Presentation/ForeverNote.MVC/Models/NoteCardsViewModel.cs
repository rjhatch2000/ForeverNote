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
        /// <summary>The notebook that the page is about. Only cards of notes in another one show where they are.</summary>
        public string NotebookId { get; set; }
        public bool CanPin { get; set; } = true;
    }
}
