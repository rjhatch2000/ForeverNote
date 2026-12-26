using ForeverNote.Core.Models.Notebooks;
using OfficeOpenXml.Export.ToDataTable;

namespace ForeverNote.MVC.Models
{
    public class SidebarNavigationViewModel
    {
        //TODO: Get from Settings
        public string CompanyName { get; set; } = "Forever Note";
        //TODO: Get from Settings
        public string CompanyLogo { get; set; } = "/img/ForeverNote_Logo.png";

        public int PinnedCount {  get; set; }
        //public int RecentCount {  get; set; }
        public int NotesCount {  get; set; }

        public IList<NotebookListModel> NotebookHierarchy { get; set; }

        //TODO: Will need tags..

        public int TrashCount {  get; set; }
    }
}
