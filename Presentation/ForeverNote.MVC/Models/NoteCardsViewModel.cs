using ForeverNote.Core.Domain.Notes;
using ForeverNote.Services.Notes;

namespace ForeverNote.MVC.Models
{
    public class NoteCardsViewModel
    {
        public string NotebookUrlPrefix { get; set; } = null!;
        public IList<Note> Notes { get; set; } = null!;
        public string NoteWidth { get; set; } = "col-md-12";
        /// <summary>The note that is open next to the cards</summary>
        public string? ActiveNoteId { get; set; }
        /// <summary>The notebook that the page is about. Only cards of notes in another one show where they are.</summary>
        public string? NotebookId { get; set; }
        public bool CanPin { get; set; } = true;
        /// <summary>The number of notes in the whole list</summary>
        public int Total { get; set; }
        /// <summary>Null when these are the last ones</summary>
        public MoreNotesViewModel? More { get; set; }
    }

    /// <summary>What note-list.js asks for when the end of the list comes near</summary>
    public record MoreNotesViewModel(NoteListKind Kind, string? Value, string? ActiveNoteId = null);
}
