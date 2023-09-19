namespace ForeverNote.Blazor.Services
{
    // https://chrissainty.com/3-ways-to-communicate-between-components-in-blazor/
    public class AppState
    {
        private readonly NotebookService _notebookService;

        public AppState(
            NotebookService notebookService
        )
        {
            _notebookService = notebookService;
        }

        // Global
        public event Action OnChange;
        private void NotifyStateChanged() => OnChange?.Invoke();

        #region Notebooks

        private IList<KeyValuePair<string, string>> _notebookSelectList = null;
        public IList<KeyValuePair<string, string>> NotebookSelectList
        {
            get
            {
                if (_notebookSelectList == null)
                    _notebookSelectList = _notebookService.GetNotebookSelectList().Result;
                return _notebookSelectList;
            }
        }

        private IList<Core.Domain.Notebooks.Notebook> _notebooks = null;
        public IList<Core.Domain.Notebooks.Notebook> Notebooks
        {
            get
            {
                if (_notebooks == null)
                    _notebooks = _notebookService.GetNotebooks().Result;
                return _notebooks;
            }
        }

        private IList<Core.Models.Notebooks.NotebookListModel> _notebookHierarchy = null;
        public IList<Core.Models.Notebooks.NotebookListModel> NotebookHierarchy {
            get
            {
                if (_notebookHierarchy == null)
                    _notebookHierarchy = _notebookService.GetNotebookHierarchy().Result;
                return _notebookHierarchy;
            }
        }

        public async Task UpdateNotebooksAsync()
        {
            _notebookService.ClearCache();
            
            _notebookSelectList = await _notebookService.GetNotebookSelectList();
            _notebooks = await _notebookService.GetNotebooks();
            _notebookHierarchy = await _notebookService.GetNotebookHierarchy();

            NotifyStateChanged();
        }

        #endregion

    }
}
