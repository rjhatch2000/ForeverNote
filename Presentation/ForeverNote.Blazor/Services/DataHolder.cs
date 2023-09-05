using ForeverNote.Core.Models.Notebooks;

namespace ForeverNote.Blazor.Services
{
    public class DataHolder
    {
        private readonly NotebookService _notebookService;
        private IList<NotebookListModel> notebooks;

        public DataHolder(
            NotebookService notebookService
            ) 
        {
            _notebookService = notebookService;
        }

        public IList<NotebookListModel> NotebookListModels
        {
            get
            {
                if (notebooks == null)
                {
                    notebooks = _notebookService.GetNotebooks().Result;
                }
                return notebooks;
            }
        }

        public void Clear()
        {
            notebooks = null;
        }
    }
}
