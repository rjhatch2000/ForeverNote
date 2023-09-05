using ForeverNote.Core.Domain.Notebooks;
using ForeverNote.Core.Models.Notebooks;

namespace ForeverNote.API.Factories.Notebooks
{
    public interface INotebookFactory
    {
        IList<NotebookListModel> GetNotebookHierarchy(IList<Notebook> notebooks);
    }
}
