using ForeverNote.Core.Domain.Notebooks;

namespace ForeverNote.Blazor.Models
{
    public class NotebookModel
    {
        public Notebook Notebook { get; set; }

        public IList<NotebookModel> ChildNotebooks { get; set; }
    }
}
