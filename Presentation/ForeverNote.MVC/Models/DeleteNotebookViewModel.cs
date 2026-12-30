using Microsoft.AspNetCore.Mvc.Rendering;

namespace ForeverNote.MVC.Models
{
    public enum DeletedNotebookNotes
    {
        Trash,
        Move,
        Delete,
    }

    public class DeleteNotebookViewModel
    {
        public string NotebookId { get; set; } = null!;

        /// <summary>What happens to the notes in the notebook</summary>
        public DeletedNotebookNotes Notes { get; set; }

        /// <summary>The notebook to move the notes to</summary>
        public string? NewNotebookId { get; set; }

        public string Name { get; set; } = null!;
        public int NoteCount { get; set; }
        public int SubNotebookCount { get; set; }
        /// <summary>Whether this notebook, or one inside it, is the Inbox</summary>
        public bool HasInbox { get; set; }
        public IList<SelectListItem> AvailableNotebooks { get; set; } = null!;
    }
}
