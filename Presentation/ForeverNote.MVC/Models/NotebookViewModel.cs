using ForeverNote.Core.Domain.Notebooks;
using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Domain.Projects;

namespace ForeverNote.MVC.Models
{
    public class NotebookViewModel
    {
        public Notebook Notebook { get; set; } = null!;
        public IList<Notebook> ParentNotebooks { get; set; } = null!;
        /// <summary>The ones that point to this notebook</summary>
        public IList<Project> Projects { get; set; } = null!;
        public NoteCardsViewModel Cards { get; set; } = null!;
        public EditNotebookViewModel Edit { get; set; } = null!;
        public DeleteNotebookViewModel Delete { get; set; } = null!;
    }
}
