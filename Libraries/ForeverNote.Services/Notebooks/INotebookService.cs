using ForeverNote.Core;
using ForeverNote.Core.Domain.Notebooks;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ForeverNote.Services.Notebooks
{
    public interface INotebookService
    {
        /// <summary>
        /// Gets all notebooks
        /// </summary>
        /// <param name="parentId"></param>
        /// <param name="notebookName">Notebook name</param>
        /// <param name="pageIndex">Page index</param>
        /// <param name="pageSize">Page size</param>
        /// <returns>Notebooks</returns>
        Task<IPagedList<Notebook>> GetAllNotebooks(string parentId = null, string notebookName = "",
            int pageIndex = 0, int pageSize = int.MaxValue);

        /// <summary>
        /// Gets all notebooks
        /// </summary>
        /// <returns>Notebooks</returns>
        Task<IList<Notebook>> GetMenuNotebooks();

        /// <summary>
        /// Gets all notebooks by parent notebook
        /// </summary>
        /// <param name="parentNotebookId">Parent notebook id</param>
        /// <param name="includeAllLevels">A value indicates if we should load all child levels</param>
        /// <returns>Notebooks</returns>
        Task<IList<Notebook>> GetAllNotebooksByParentNotebookId(
            string parentNotebookId = "",
            bool includeAllLevels = false
        );

        /////// <summary>
        /////// Gets all notebooks displayed on the home page
        /////// </summary>
        /////// <returns>Notebooks</returns>
        ////Task<IList<Notebook>> GetAllNotebooksDisplayedOnHomePage();

        /////// <summary>
        /////// Gets all notebooks displayed that should be visible on the home page, in featured products section
        /////// </summary>
        ////Task<IList<Notebook>> GetAllNotebooksFeaturedProductsOnHomePage();

        /////// <summary>
        /////// Gets all notebooks that should be displayed in search box
        /////// </summary>
        /////// <returns>Notebooks</returns>
        ////Task<IList<Notebook>> GetAllNotebooksSearchBox();

        /// <summary>
        /// Get notebook breadcrumb 
        /// </summary>
        /// <param name="notebook">Notebook</param>
        /// <returns>Notebook breadcrumb </returns>
        Task<IList<Notebook>> GetNotebookBreadCrumb(Notebook notebook);

        /// <summary>
        /// Get notebook breadcrumb
        /// </summary>
        /// <param name="notebook">Notebook</param>
        /// <param name="allNotebooks">All notebooks</param>
        /// <returns>Notebook breadcrumb </returns>
        IList<Notebook> GetNotebookBreadCrumb(Notebook notebook, IList<Notebook> allNotebooks);

        /// <summary>
        /// Get formatted notebook breadcrumb
        /// </summary>
        /// <param name="notebook">Notebook</param>
        /// <param name="separator">Separator</param>
        /// <param name="languageId">Language id for localization</param>
        /// <returns>Formatted breadcrumb</returns>
        Task<string> GetFormattedBreadCrumb(Notebook notebook, string separator = ">>", string languageId = "");

        /// <summary>
        /// Get formatted notebook breadcrumb
        /// </summary>
        /// <param name="notebook">Notebook</param>
        /// <param name="allNotebooks">All notebooks</param>
        /// <param name="separator">Separator</param>
        /// <param name="languageId">Language id for localization</param>
        /// <returns>Formatted breadcrumb</returns>
        string GetFormattedBreadCrumb(Notebook notebook,
            IList<Notebook> allNotebooks, string separator = ">>", string languageId = "");

        /////// <summary>
        /////// Gets all notebooks filtered by discount id
        /////// </summary>
        /////// <returns>Notebooks</returns>
        ////Task<IList<Notebook>> GetAllNotebooksByDiscount(string discountId);

        /// <summary>
        /// Gets a notebook
        /// </summary>
        /// <param name="notebookId">Notebook identifier</param>
        /// <returns>Notebook</returns>
        Task<Notebook> GetNotebookById(string notebookId);

        /// <summary>
        /// Gets the notebook for notes without a notebook, or null when there is none yet
        /// </summary>
        Task<Notebook> GetInbox();

        /// <summary>
        /// Gets the notebook for notes without a notebook, and makes it when there is none yet
        /// </summary>
        Task<Notebook> GetOrCreateInbox();

        /// <summary>
        /// Inserts the new notebook
        /// </summary>
        /// <param name="notebook">Notebook</param>
        Task InsertNotebook(Notebook notebook);

        /// <summary>
        /// Updates the existing notebook
        /// </summary>
        /// <param name="notebook">Notebook</param>
        Task UpdateNotebook(Notebook notebook);

        /// <summary>
        /// Remembers whether the menu shows the notebooks below this one
        /// </summary>
        Task SetNavigationExpanded(string notebookId, bool isExpanded);

        /// <summary>
        /// Moves a notebook one place up or down between the ones with the same parent. That
        /// changes their <see cref="Notebook.DisplayOrder"/>. New ones come after the ones that were moved.
        /// </summary>
        Task MoveNotebook(string notebookId, bool isUp);

        /// <summary>
        /// Deletes the existing notebook, and all notebooks below it
        /// </summary>
        /// <param name="notebook">Notebook</param>
        /// <param name="permanentlyDeleteNotes">If true, this will permanently delete the notes in the notebooks. Notes that already were in the trash stay there.</param>
        /// <param name="newNotebookId">The notebook to move the notes to. If blank, it will soft delete the notes, and remove the notebook</param>
        Task DeleteNotebook(
            Notebook notebook,
            bool permanentlyDeleteNotes = false,
            string newNotebookId = null
        );
    }
}
