using ForeverNote.Core.Domain.Notebooks;
using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Domain.Projects;

namespace ForeverNote.MVC.Models
{
    public class NotebookViewModel
    {
        public Notebook Notebook { get; set; }
        public IList<Notebook> ParentNotebooks { get; set; }
        /// <summary>The ones that point to this notebook</summary>
        public IList<Project> Projects { get; set; }
        public NoteCardsViewModel Cards { get; set; }
        public EditNotebookViewModel Edit { get; set; }
        public DeleteNotebookViewModel Delete { get; set; }
    }
}
