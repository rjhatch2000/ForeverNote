using ForeverNote.Core.Domain.Notebooks;
using ForeverNote.Core.Domain.Notes;

namespace ForeverNote.MVC.Models
{
    public class NotebookViewModel
    {
        public Notebook Notebook { get; set; }
        public IList<Notebook> ParentNotebooks { get; set; }
        public NoteCardsViewModel Cards { get; set; }
        public EditNotebookViewModel Edit { get; set; }
        public DeleteNotebookViewModel Delete { get; set; }
    }
}
