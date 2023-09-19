namespace Bootstrap5.Services
{
    // https://chrissainty.com/3-ways-to-communicate-between-components-in-blazor/
    public class BootstrapAppState
    {
        // Global
        public event Action OnChange;
        private void NotifyStateChanged() => OnChange?.Invoke();

        //TODO: Should I have a global "clear" or something to handle off item clicks in the DOM

        #region Drop Down

        public string SelectedDropDownId { get; private set; }

        public void SetDropDown(string id)
        {
            SelectedDropDownId = id;
            NotifyStateChanged();
        }

        #endregion

        public event Action OnNotebooksChanged;
        public bool UpdateNotebooks { get; private set; }

        public void SetUpdateNotebooks(bool setting)
        {
            UpdateNotebooks = setting;
            if (!setting)
                OnNotebooksChanged?.Invoke();
        }

        //public
    }
}
