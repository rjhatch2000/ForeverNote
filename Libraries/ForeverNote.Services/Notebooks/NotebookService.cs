using ForeverNote.Core;
using ForeverNote.Services.Tasks;
using ForeverNote.Core.Caching;
using ForeverNote.Core.Caching.Constants;
using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Media;
using ForeverNote.Core.Domain.Notebooks;
using ForeverNote.Core.Domain.Notes;
using ForeverNote.Services.Notes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ForeverNote.Services.Notebooks
{
    /// <summary>
    /// Notebook service
    /// </summary>
    public class NotebookService : INotebookService
    {
        #region Fields

        // One at a time, so two notes that are saved together don't both make an Inbox
        private static readonly SemaphoreSlim _inboxLock = new(1, 1);

        private readonly ICacheBase _cacheBase;
        private readonly IRepository<Notebook> _notebookRepository;
        private readonly IRepository<Note> _noteRepository;
        private readonly IRepository<Picture> _pictureRepository;
        private readonly ContentStore _contentStore;
        private readonly IServiceProvider _serviceProvider;

        #endregion

        #region Ctor

        /// <summary>
        /// Ctor
        /// </summary>
        /// <param name="cacheBase">Cache manager</param>
        /// <param name="notebookRepository">Notebook repository</param>
        /// <param name="noteRepository">Note repository</param>
        /// <param name="pictureRepository">Picture repository</param>
        /// <param name="contentStore">Content of the pictures</param>
        public NotebookService(
            ICacheBase cacheBase,
            IRepository<Notebook> notebookRepository,
            IRepository<Note> noteRepository,
            IRepository<Picture> pictureRepository,
            ContentStore contentStore,
            IServiceProvider serviceProvider
        )
        {
            _cacheBase = cacheBase;
            _notebookRepository = notebookRepository;
            _noteRepository = noteRepository;
            _pictureRepository = pictureRepository;
            _contentStore = contentStore;
            _serviceProvider = serviceProvider;
        }

        #endregion

        #region Methods

        /// <summary>
        /// Gets all notebooks
        /// </summary>
        /// <param name="parentId">Parent Id</param>
        /// <param name="notebookName">Notebook name</param>
        /// <param name="storeId">Store ident</param>
        /// <param name="pageIndex">Page index</param>
        /// <param name="pageSize">Page size</param>
        /// <param name="showHidden">A value that indicates if it should shows hidden records</param>
        /// <returns>Notebooks</returns>
        public virtual async Task<IPagedList<Notebook>> GetAllNotebooks(
            string parentId = null,
            string notebookName = "",
            int pageIndex = 0,
            int pageSize = int.MaxValue
        )
        {
            var query = from c in _notebookRepository.Table
                        select c;

            if (!string.IsNullOrWhiteSpace(notebookName))
                query = query.Where(m => m.Name.ToLower().Contains(notebookName.ToLower()));

            if (parentId != null)
                query = query.Where(m => m.ParentNotebookId == parentId);

            ////if (!CommonHelper.IgnoreAcl || (!string.IsNullOrEmpty(storeId) && !CommonHelper.IgnoreStoreLimitations))
            ////{
            ////    if (!showHidden && !CommonHelper.IgnoreAcl)
            ////    {
            ////        //Limited to customer group (access control list)
            ////        var allowedCustomerGroupsIds = _workContext.CurrentCustomer.GetCustomerGroupIds();
            ////        query = from p in query
            ////                where !p.LimitedToGroups || allowedCustomerGroupsIds.Any(x => p.CustomerGroups.Contains(x))
            ////                select p;
            ////    }
            ////    if (!string.IsNullOrEmpty(storeId) && !CommonHelper.IgnoreStoreLimitations)
            ////    {
            ////        //Limited to stores rule
            ////        query = from p in query
            ////                where !p.LimitedToStores || p.Stores.Contains(storeId)
            ////                select p;
            ////    }
            ////}

            query = query.OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name);

            //pagination
            return await Task.FromResult(new PagedList<Notebook>(query, pageIndex, pageSize));
        }

        /// <summary>
        /// Gets notebooks for menu
        /// </summary>
        /// <returns>Notebooks</returns>
        public virtual async Task<IList<Notebook>> GetMenuNotebooks()
        {

            var query = from c in _notebookRepository.Table
                        select c;

            ////query = query.Where(c => c.Published && c.IncludeInMenu);

            ////switch (CommonHelper.IgnoreAcl)
            ////{
            ////    case true when
            ////        string.IsNullOrEmpty(_workContext.CurrentStore.Id) || CommonHelper.IgnoreStoreLimitations:
            ////        return await Task.FromResult(query.ToList());
            ////    case false:
            ////        {
            ////            //Limited to customer group (access control list)
            ////            var allowedCustomerGroupsIds = _workContext.CurrentCustomer.GetCustomerGroupIds();
            ////            query = from p in query
            ////                    where !p.LimitedToGroups || allowedCustomerGroupsIds.Any(x => p.CustomerGroups.Contains(x))
            ////                    select p;
            ////            break;
            ////        }
            ////}

            ////if (!string.IsNullOrEmpty(_workContext.CurrentStore.Id) && !CommonHelper.IgnoreStoreLimitations)
            ////{
            ////    //Limited to stores rule
            ////    query = from p in query
            ////            where !p.LimitedToStores || p.Stores.Contains(_workContext.CurrentStore.Id)
            ////            select p;
            ////}
            return await Task.FromResult(query.ToList());
        }

        /// <summary>
        /// Gets all notebooks filtered by parent notebook identifier
        /// </summary>
        /// <param name="parentNotebookId">Parent notebook identifier</param>
        /// <param name="showHidden">A value that indicates if it should shows hidden records</param>
        /// <param name="includeAllLevels">A value that indicates if we should load all child levels</param>
        /// <returns>Notebooks</returns>
        public virtual async Task<IList<Notebook>> GetAllNotebooksByParentNotebookId(string parentNotebookId = "",
            bool includeAllLevels = false)
        {
            //////var storeId = _workContext.CurrentStore.Id;
            //////var customer = _workContext.CurrentCustomer;

            var key = string.Format(CacheKey.NOTEBOOKS_BY_PARENT_NOTEBOOK_ID_KEY, parentNotebookId, /*showHidden, customer.Id, storeId, */ includeAllLevels); //TODO: Cleanup
            return await _cacheBase.GetAsync(key, async () =>
            {
                var query = _notebookRepository.Table.Where(c => c.ParentNotebookId == parentNotebookId);
                ////if (!showHidden)
                ////    query = query.Where(c => c.Published);

                ////if (!showHidden && (!CommonHelper.IgnoreAcl || !CommonHelper.IgnoreStoreLimitations))
                ////{
                ////    if (!CommonHelper.IgnoreAcl)
                ////    {
                ////        //Limited to customer groups rules
                ////        var allowedCustomerGroupsIds = _workContext.CurrentCustomer.GetCustomerGroupIds();
                ////        query = from p in query
                ////                where !p.LimitedToGroups || allowedCustomerGroupsIds.Any(x => p.CustomerGroups.Contains(x))
                ////                select p;
                ////    }
                ////    if (!CommonHelper.IgnoreStoreLimitations)
                ////    {
                ////        //Limited to stores rules
                ////        query = from p in query
                ////                where !p.LimitedToStores || p.Stores.Contains(storeId)
                ////                select p;
                ////    }

                ////}
                var notebooks = query.OrderBy(x => x.DisplayOrder).ToList();
                if (!includeAllLevels) return notebooks;
                var childNotebooks = new List<Notebook>();
                //add child levels
                foreach (var notebook in notebooks)
                {
                    childNotebooks.AddRange(await GetAllNotebooksByParentNotebookId(notebook.Id, true));
                }
                notebooks.AddRange(childNotebooks);
                return notebooks;
            });
        }

        /////// <summary>
        /////// Gets all notebooks that should be displayed on the home page
        /////// </summary>
        /////// <param name="showHidden">A value that indicates if it should shows hidden records</param>
        /////// <returns>Notebooks</returns>
        ////public virtual async Task<IList<Notebook>> GetAllNotebooksDisplayedOnHomePage()
        ////{
        ////    var query = _notebookRepository.Table
        ////        .Where(x => x.ShowOnHomePage)
        ////        .OrderBy(x => x.DisplayOrder);
        ////    var notebooks = await Task.FromResult(query.ToList());
        ////    ////if (!showHidden)
        ////    ////{
        ////    ////    notebooks = notebooks
        ////    ////        .Where(c => _aclService.Authorize(c, _workContext.CurrentCustomer) && _aclService.Authorize(c, _workContext.CurrentStore.Id))
        ////    ////        .ToList();
        ////    ////}

        ////    return notebooks;
        ////}

        /////// <summary>
        /////// Gets all featured products from notebooks that should be displayed on the home page
        /////// </summary>
        /////// <param name="showHidden">A value that indicates if it should shows hidden records</param>
        /////// <returns>Notebooks</returns>
        ////public virtual async Task<IList<Notebook>> GetAllNotebooksFeaturedProductsOnHomePage()
        ////{
        ////    var query = _notebookRepository.Table
        ////            .Where(x => x.Published && x.FeaturedProductsOnHomePage)
        ////            .OrderBy(x => x.DisplayOrder);

        ////    var notebooks = await Task.FromResult(query.ToList());
        ////    if (!showHidden)
        ////    {
        ////        notebooks = notebooks
        ////            .Where(c => _aclService.Authorize(c, _workContext.CurrentCustomer) && _aclService.Authorize(c, _workContext.CurrentStore.Id))
        ////            .ToList();
        ////    }
        ////    return notebooks;
        ////}

        /// <summary>
        /// Gets all notebooks displayed in the search box
        /// </summary>
        /// <returns>Notebooks</returns>
        ////public virtual async Task<IList<Notebook>> GetAllNotebooksSearchBox()
        ////{
        ////    var query = _notebookRepository.Table
        ////        .Where(x => x.ShowOnSearchBox)
        ////        .OrderBy(x => x.SearchBoxDisplayOrder);

        ////    var notebooks = (await Task.FromResult(query.ToList()))
        ////        ////.Where(c => _aclService.Authorize(c, _workContext.CurrentCustomer) && _aclService.Authorize(c, _workContext.CurrentStore.Id))
        ////        .ToList();

        ////    return notebooks;
        ////}

        /// <summary>
        /// Get notebook breadcrumb 
        /// </summary>
        /// <param name="notebook">Notebook</param>
        /// <returns>Notebook breadcrumb </returns>
        public virtual async Task<IList<Notebook>> GetNotebookBreadCrumb(Notebook notebook)
        {
            var result = new List<Notebook>();

            //used to avoid circular references
            var alreadyProcessedNotebookIds = new List<string>();

            while (notebook != null && //not null                
                ////(showHidden || notebook.Published) && //published
                ////(showHidden || _aclService.Authorize(notebook, _workContext.CurrentCustomer)) && //limited to customer groups
                ////(showHidden || _aclService.Authorize(notebook, _workContext.CurrentStore.Id)) && //limited to store
                !alreadyProcessedNotebookIds.Contains(notebook.Id))
            {
                result.Add(notebook);

                alreadyProcessedNotebookIds.Add(notebook.Id);

                notebook = await GetNotebookById(notebook.ParentNotebookId);
            }
            result.Reverse();
            return result;
        }

        /// <summary>
        /// Get notebook breadcrumb 
        /// </summary>
        /// <param name="notebook">Notebook</param>
        /// <param name="allNotebooks">All notebooks</param>
        /// <returns>Notebook breadcrumb </returns>
        public virtual IList<Notebook> GetNotebookBreadCrumb(Notebook notebook, IList<Notebook> allNotebooks)
        {
            var result = new List<Notebook>();

            //used to avoid circular references
            var alreadyProcessedNotebookIds = new List<string>();

            while (notebook != null && //not null                
                ////(showHidden || notebook.Published) && //published
                ////(showHidden || _aclService.Authorize(notebook, _workContext.CurrentCustomer)) && //limited to customer groups
                ////(showHidden || _aclService.Authorize(notebook, _workContext.CurrentStore.Id)) && //limited to store
                !alreadyProcessedNotebookIds.Contains(notebook.Id)) //avoid circular references
            {
                result.Add(notebook);

                alreadyProcessedNotebookIds.Add(notebook.Id);

                notebook = (from c in allNotebooks
                            where c.Id == notebook.ParentNotebookId
                            select c).FirstOrDefault();
            }
            result.Reverse();
            return result;
        }

        /// <summary>
        /// Get formatted notebook breadcrumb 
        /// Note: ACL and store acl are ignored
        /// </summary>
        /// <param name="notebook">Notebook</param>
        /// <param name="separator">Separator</param>
        /// <param name="languageId">Language ID</param>
        /// <returns>Formatted breadcrumb</returns>
        public virtual async Task<string> GetFormattedBreadCrumb(Notebook notebook, string separator = ">>", string languageId = "")
        {
            var result = string.Empty;

            var breadcrumb = await GetNotebookBreadCrumb(notebook);
            for (var i = 0; i <= breadcrumb.Count - 1; i++)
            {
                ////var notebookName = breadcrumb[i].GetTranslation(x => x.Name, languageId); //TODO: Need the Translations at some point...
                var notebookName = breadcrumb[i].Name;
                result = string.IsNullOrEmpty(result)
                    ? notebookName
                    : $"{result} {separator} {notebookName}";
            }

            return result;
        }
        /// <summary>
        /// Get formatted notebook breadcrumb 
        /// Note: ACL and store acl are ignored
        /// </summary>
        /// <param name="notebook">Notebook</param>
        /// <param name="allNotebooks">All notebooks</param>
        /// <param name="separator">Separator</param>
        /// <param name="languageId">Language ID</param>
        /// <returns>Formatted breadcrumb</returns>
        public virtual string GetFormattedBreadCrumb(Notebook notebook,
            IList<Notebook> allNotebooks, string separator = ">>", string languageId = "")
        {
            var result = string.Empty;

            var breadcrumb = GetNotebookBreadCrumb(notebook, allNotebooks);
            for (var i = 0; i <= breadcrumb.Count - 1; i++)
            {
                ////var notebookName = breadcrumb[i].GetTranslation(x => x.Name, languageId); //TODO: Get the translation
                var notebookName = breadcrumb[i].Name;
                result = string.IsNullOrEmpty(result)
                    ? notebookName
                    : $"{result} {separator} {notebookName}";
            }

            return result;
        }

        /////// <summary>
        /////// Gets all notebooks by discount id
        /////// </summary>
        /////// <returns>Notebooks</returns>
        ////public virtual async Task<IList<Notebook>> GetAllNotebooksByDiscount(string discountId)
        ////{
        ////    var query = from c in _notebookRepository.Table
        ////                where c.AppliedDiscounts.Any(x => x == discountId)
        ////                select c;

        ////    return await Task.FromResult(query.ToList());
        ////}

        /// <summary>
        /// Gets a notebook
        /// </summary>
        /// <param name="notebookId">Notebook identifier</param>
        /// <returns>Notebook</returns>
        public virtual async Task<Notebook> GetNotebookById(string notebookId)
        {
            var key = string.Format(CacheKey.NOTEBOOKS_BY_ID_KEY, notebookId);
            return await _cacheBase.GetAsync(key, () => _notebookRepository.GetByIdAsync(notebookId));
        }

        public virtual async Task<Notebook> GetInbox()
        {
            var notebooks = await GetAllNotebooks();
            // One that the user made is as good as one that the app made
            return notebooks.FirstOrDefault(x => x.IsInbox) ??
                notebooks
                    .Where(x => string.Equals(x.Name?.Trim(), "Inbox", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(x => string.IsNullOrEmpty(x.ParentNotebookId) ? 0 : 1)
                    .FirstOrDefault();
        }

        public virtual async Task<Notebook> GetOrCreateInbox()
        {
            await _inboxLock.WaitAsync();
            try
            {
                var inbox = await GetInbox();
                if (inbox == null)
                {
                    inbox = new Notebook { Name = "Inbox", ParentNotebookId = "", IsInbox = true };
                    await InsertNotebook(inbox);
                }
                else if (!inbox.IsInbox)
                {
                    // From now on it can have any name
                    await _notebookRepository.UpdateField(inbox.Id, x => x.IsInbox, true);
                    await _cacheBase.RemoveByPrefix(CacheKey.NOTEBOOKS_PATTERN_KEY);
                    inbox.IsInbox = true;
                }
                return inbox;
            }
            finally
            {
                _ = _inboxLock.Release();
            }
        }

        /// <summary>
        /// Inserts notebook
        /// </summary>
        /// <param name="notebook">Notebook</param>
        public virtual async Task InsertNotebook(Notebook notebook)
        {
            if (notebook == null)
                throw new ArgumentNullException(nameof(notebook));

            if (notebook.DisplayOrder == 0)
                notebook.DisplayOrder = GetLastDisplayOrder(notebook);

            _ = await _notebookRepository.InsertAsync(notebook);

            //cache
            await _cacheBase.RemoveByPrefix(CacheKey.NOTEBOOKS_PATTERN_KEY);
            await _cacheBase.RemoveByPrefix(CacheKey.NOTES_PATTERN_KEY);

            //////event notification
            ////await _mediator.EntityInserted(notebook);
        }

        /// <summary>
        /// Updates the notebook
        /// </summary>
        /// <param name="notebook">Notebook</param>
        public virtual async Task UpdateNotebook(Notebook notebook)
        {
            if (notebook == null)
                throw new ArgumentNullException(nameof(notebook));
            if (string.IsNullOrEmpty(notebook.ParentNotebookId))
                notebook.ParentNotebookId = "";

            //validate notebook hierarchy
            var parentNotebook = await GetNotebookById(notebook.ParentNotebookId);
            while (parentNotebook != null)
            {
                if (notebook.Id == parentNotebook.Id)
                {
                    notebook.ParentNotebookId = "";
                    break;
                }
                parentNotebook = await GetNotebookById(parentNotebook.ParentNotebookId);
            }

            // Its place was between other notebooks
            var oldParentId = _notebookRepository.Table.Where(x => x.Id == notebook.Id).Select(x => x.ParentNotebookId).FirstOrDefault();
            if ((oldParentId ?? "") != notebook.ParentNotebookId)
                notebook.DisplayOrder = GetLastDisplayOrder(notebook);

            _ = await _notebookRepository.UpdateAsync(notebook);

            //cache
            await _cacheBase.RemoveByPrefix(CacheKey.NOTEBOOKS_PATTERN_KEY);
            await _cacheBase.RemoveByPrefix(CacheKey.NOTES_PATTERN_KEY);

            //////event notification
            ////await _mediator.EntityUpdated(notebook);
        }

        public virtual async Task SetNavigationExpanded(string notebookId, bool isExpanded)
        {
            await _notebookRepository.UpdateField(notebookId, x => x.NavigationExpanded, isExpanded);

            await _cacheBase.RemoveByPrefix(CacheKey.NOTEBOOKS_PATTERN_KEY);
        }

        /// <summary>
        /// The place after the notebooks with the same parent, or 0 when those are in the order of their names
        /// </summary>
        private int GetLastDisplayOrder(Notebook notebook)
        {
            var parentId = notebook.ParentNotebookId ?? "";
            var last = _notebookRepository.Table
                .Where(x => (x.ParentNotebookId ?? "") == parentId && x.Id != notebook.Id)
                .Max(x => (int?)x.DisplayOrder) ?? 0;
            return last > 0 ? last + 1 : 0;
        }

        public virtual async Task MoveNotebook(string notebookId, bool isUp)
        {
            // In the order of the menu
            var notebooks = await GetAllNotebooks();
            var parentId = notebooks.First(x => x.Id == notebookId).ParentNotebookId ?? "";
            var siblings = notebooks.Where(x => (x.ParentNotebookId ?? "") == parentId).ToList();
            var from = siblings.FindIndex(x => x.Id == notebookId);
            var to = isUp ? from - 1 : from + 1;
            if (to < 0 || to >= siblings.Count)
                return;

            (siblings[from], siblings[to]) = (siblings[to], siblings[from]);
            for (var i = 0; i < siblings.Count; i++)
            {
                if (siblings[i].DisplayOrder != i + 1)
                    await _notebookRepository.UpdateField(siblings[i].Id, x => x.DisplayOrder, i + 1);
            }

            await _cacheBase.RemoveByPrefix(CacheKey.NOTEBOOKS_PATTERN_KEY);
        }

        /// <summary>
        /// Delete notebook
        /// </summary>
        /// <param name="notebook">Notebook</param>
        /// <param name="permanentlyDeleteNotes">If true, this will permanently delete the notes in the notebooks. Notes that already were in the trash stay there.</param>
        /// <param name="newNotebookId">The notebook to move the notes to. If blank, it will soft delete the notes, and remove the notebook</param>
        public virtual async Task DeleteNotebook(
            Notebook notebook,
            bool permanentlyDeleteNotes = false,
            string newNotebookId = null
        )
        {
            if (notebook == null)
                throw new ArgumentNullException(nameof(notebook));

            var notebooks = await GetAllNotebooksByParentNotebookId(notebook.Id, includeAllLevels: true);
            var notebookIds = notebooks.Select(x => x.Id).Append(notebook.Id).ToList();

            // The notes would be lost in a notebook that doesn't exist
            if (string.IsNullOrEmpty(newNotebookId))
                newNotebookId = null;
            else if (notebookIds.Contains(newNotebookId) || await GetNotebookById(newNotebookId) == null)
                throw new ArgumentException("The notes can't be moved to this notebook.", nameof(newNotebookId));

            // The notes first, so none is left without its notebook when something goes wrong
            if (permanentlyDeleteNotes)
            {
                var noteService = (INoteService)_serviceProvider.GetService(typeof(INoteService));
                foreach (var note in await noteService.GetNotesByNotebook(notebook.Id))
                    await noteService.DeleteNote(note);
            }
            else if (newNotebookId == null)
            {
                // Moving a note to the trash counts as an update
                await _noteRepository.UpdateManyAsync(
                    x => notebookIds.Contains(x.NotebookId) && !x.IsDeleted,
                    UpdateBuilder<Note>.Create()
                        .Set(x => x.IsDeleted, true)
                        .Set(x => x.UpdatedOnUtc, DateTime.UtcNow)
                        .Set(x => x.NotebookId, null)
                );
            }

            // All of them, or the ones that already were in the trash
            await _noteRepository.UpdateManyAsync(
                x => notebookIds.Contains(x.NotebookId),
                UpdateBuilder<Note>.Create().Set(x => x.NotebookId, newNotebookId)
            );

            _ = await _notebookRepository.DeleteAsync(notebooks.Append(notebook));

            var pictureIds = notebooks.Append(notebook).Select(x => x.PictureId).Where(x => !string.IsNullOrEmpty(x)).ToList();
            if (pictureIds.Count > 0)
            {
                await _pictureRepository.DeleteManyAsync(x => pictureIds.Contains(x.Id));
                _contentStore.Delete(pictureIds);
            }

            //clear cache
            await _cacheBase.RemoveByPrefix(CacheKey.NOTEBOOKS_PATTERN_KEY);
            await _cacheBase.RemoveByPrefix(CacheKey.NOTES_PATTERN_KEY);

            //////event notification
            ////await _mediator.EntityDeleted(notebook);
        }

        #endregion

    }
}
