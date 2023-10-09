using Microsoft.Extensions.Caching.Memory;
//TODO: Anywhere I use this, I think I need the IDisposable implementation
namespace ForeverNote.Blazor.Services
{
    // https://chrissainty.com/3-ways-to-communicate-between-components-in-blazor/
    public class AppState
    {
        private readonly NotebookWrapper _notebookWrapper;
        private readonly TrashWrapper _trashWrapper;

        public AppState(
            NotebookWrapper notebookWrapper,
            TrashWrapper trashWrapper
        )
        {
            _notebookWrapper = notebookWrapper;
            _trashWrapper = trashWrapper;
        }

        // Global
        public event Action OnChange;
        private void NotifyStateChanged() => OnChange?.Invoke();

        ////private string _catFact = null;
        ////public string CatFact
        ////{
        ////    get
        ////    {
        ////        if (string.IsNullOrEmpty(_catFact))
        ////            _catFact = _notebookWrapper.GetCatFact().Result;
        ////        return _catFact;
        ////    }
        ////}

        #region Notebooks

        private IList<KeyValuePair<string, string>> _notebookSelectList = null;
        public IList<KeyValuePair<string, string>> NotebookSelectList
        {
            get
            {
                if (_notebookSelectList == null)
                    _notebookSelectList = _notebookWrapper.GetNotebookSelectList().Result;
                return _notebookSelectList;
            }
        }

        private IList<Core.Domain.Notebooks.Notebook> _notebooks = null;
        public IList<Core.Domain.Notebooks.Notebook> Notebooks
        {
            get
            {
                if (_notebooks == null)
                    _notebooks = _notebookWrapper.GetNotebooks().Result;
                return _notebooks;
            }
        }

        private IList<Core.Models.Notebooks.NotebookListModel> _notebookHierarchy = null;
        public IList<Core.Models.Notebooks.NotebookListModel> NotebookHierarchy {
            get
            {
                if (_notebookHierarchy == null)
                    _notebookHierarchy = _notebookWrapper.GetNotebookHierarchy().Result;
                return _notebookHierarchy;
            }
        }

        private int _trashCount = -1;
        public int TrashCount
        {
            get
            {
                if (_trashCount < 0)
                    _trashCount = _trashWrapper.GetCount().Result;
                return _trashCount;
            }
        }

        public async Task UpdateNotebooksAsync(bool updateTrash)
        {
            ////_catFact = await _notebookWrapper.GetCatFact();
            _notebookWrapper.ClearCache();
            
            _notebookSelectList = await _notebookWrapper.GetNotebookSelectList();
            _notebooks = await _notebookWrapper.GetNotebooks();
            _notebookHierarchy = await _notebookWrapper.GetNotebookHierarchy();

            if (updateTrash)
                _trashCount = await _trashWrapper.GetCount();

            NotifyStateChanged();
        }

        #endregion

    }
}
