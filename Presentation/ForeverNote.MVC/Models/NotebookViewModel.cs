using ForeverNote.Core.Domain.Notebooks;
using ForeverNote.Core.Domain.Notes;

namespace ForeverNote.MVC.Models
{
    public class NotebookViewModel
    {
        public Notebook Notebook { get; set; }
        public IList<Notebook> ParentNotebooks { get; set; }
        public IList<Note> Notes { get; set; }
        /// <summary>All levels below this notebook</summary>
        public int SubNotebookCount { get; set; }
        public EditNotebookViewModel Edit { get; set; }
    }
}
