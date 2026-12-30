using ForeverNote.API.Factories.Notebooks;
using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Notebooks;
using ForeverNote.Core.Models.Extensions;
using ForeverNote.Core.Models.Notebooks;
using ForeverNote.Services.Notebooks;
using ForeverNote.Services.Notes;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Caching.Memory;

namespace ForeverNote.MVC.Factories
{
    //todo: add an interfact for this, yes?
    // TODO: Move to the Web.Common libaray, yes?
    public class NotebookWrapper
    {
        private static class CacheKeys
        {
            public const string NOTEBOOKS = "ForeverNote.Blazor.NotebookData.GetNotebooks";
            public const string HIERARCHY = "ForeverNote.Blazor.NotebookData.GetNotebookHierarchy";
            public const string SELECT_LIST = "ForeverNote.Blazor.NotebookData.GetNotebookSelectList";
            public const string PATH_NAMES = "ForeverNote.MVC.NotebookWrapper.GetPathNames";
        }

        // Part of the keys, so with the next number nothing that was cached is found anymore
        private static int _version;

        private readonly IMemoryCache _memoryCache;
        private readonly INotebookService _notebookService;
        private readonly INotebookFactory _notebookFactory;
        private readonly INoteService _noteService;
        private readonly ICurrentUser _currentUser;

        public NotebookWrapper(
            IMemoryCache memoryCache,
            INotebookService notebookService,
            INotebookFactory notebookFactory,
            INoteService noteService,
            ICurrentUser currentUser
        )
        {
            _memoryCache = memoryCache;
            _notebookService = notebookService;
            _notebookFactory = notebookFactory;
            _noteService = noteService;
            _currentUser = currentUser;
        }

        // Everyone has other notebooks
        private string GetKey(string key) => _currentUser.GetCacheKey($"{key}.{Volatile.Read(ref _version)}");

        public async Task<IList<NotebookListModel>> GetNotebookHierarchy()
        {
            var notebooks = await _memoryCache.GetOrCreateAsync(
                key: GetKey(CacheKeys.HIERARCHY),
                factory: async (cacheEntry) =>
                {
                    var notebooks = await GetNotebooks();
                    var notebookList = _notebookFactory.GetNotebookHierarchy(notebooks);
                    return notebookList;
                }
            );

            return notebooks!;
        }

        public async Task<IList<SelectListItem>> GetNotebookSelectList(
            string? ignoreNotebookId = null
        )
        {
            async Task<IList<SelectListItem>> createList()
            {
                var list = new List<SelectListItem>();
                var notebookHiearchy = await GetNotebookHierarchy();

                list.Add(new SelectListItem("{root}", ""));

                void AppendKVP(IList<NotebookListModel> currentLevelNotebooks, string prefix)
                {
                    foreach (var n in currentLevelNotebooks)
                    {
                        // If this is in the ignore list, then go to the next... (this also skips its children)
                        if (n.Id == ignoreNotebookId) continue;

                        list.Add(new SelectListItem($"{prefix}{n.Name}", n.Id));
                        if (n.Children != null && n.Children.Count > 0)
                        {
                            AppendKVP(n.Children, $"{prefix}-"); //TODO: Make this "space" configurable...
                        }
                    }
                }

                AppendKVP(notebookHiearchy, "");

                return list;
            }

            // Only the full list is cached; other lists on the same page need all of the notebooks
            return ignoreNotebookId != null
                ? await createList()
                : (await _memoryCache.GetOrCreateAsync(GetKey(CacheKeys.SELECT_LIST), _ => createList()))!;
        }

        /// <summary>
        /// The notebooks to choose from for a note. A note always is in one: without a notebook, or with one that
        /// is gone, the Inbox is selected.
        /// </summary>
        public async Task<IList<SelectListItem>> GetNoteNotebookSelectList(string notebookId)
        {
            // Copies, because the list is cached. The first one is the {root}.
            var list = (await GetNotebookSelectList())
                .Where(x => x.Value != "")
                .Select(x => new SelectListItem(x.Text, x.Value))
                .ToList();
            var isInNotebook = list.Any(x => x.Value == notebookId);

            var inbox = await _notebookService.GetInbox();
            var item = list.FirstOrDefault(x => x.Value == inbox?.Id);
            if (item == null)
            {
                // It is made when a note is saved in it
                item = new SelectListItem("Inbox", "");
                list.Insert(0, item);
            }
            if (!isInNotebook)
            {
                // What the note has now, so the page doesn't look changed
                item.Value = notebookId ?? "";
                item.Selected = true;
            }

            return list;
        }

        public async Task<string> GetInboxName()
        {
            return (await _notebookService.GetInbox())?.Name ?? "Inbox";
        }

        public async Task<IList<Notebook>> GetNotebooks()
        {

            var notebooks = await _memoryCache.GetOrCreateAsync(
                key: GetKey(CacheKeys.NOTEBOOKS),
                factory: async (cacheEntry) =>
                {
                    var notebooks = await _notebookService.GetAllNotebooks();
                    return notebooks;
                }
            );

            return notebooks!;
        }

        ////public async IAsyncEnumerable<Task> UpdateNotesAsync(string notebookIdToDelete, string notebookIdToMoveTo)
        ////{
        ////    // Get all of the notes that exist for the notebook that is being deleted
        ////    var notes = (await _noteService.GetNotesByNotebook(notebookIdToDelete)).AsEnumerable().ToAsyncEnumerable();

        ////    await foreach (var note in notes)
        ////    {
        ////        note.NotebookId = notebookIdToMoveTo;

        ////        if (string.IsNullOrEmpty(notebookIdToMoveTo))
        ////        {
        ////            note.IsDeleted = true;
        ////        }

        ////        // Yield the update task for each note
        ////        yield return _noteService.UpdateNote(note, updateUpdatedOnField: false);
        ////    }
        ////}

        //TODO: This method contents needs to be part of the _notebookService.DeleteNotebook, instead of inside the Blazor service
        public async Task DeleteNotebook(
            Notebook notebookToDelete,
            bool permanentlyDelete,
            string notebookIdToMoveTo
        )
        {
            //TODO: Also need to delete the child notebooks...

            ////// Get all the update tasks using the UpdateNotesAsync method
            ////var updateTasks = UpdateNotesAsync(notebookToDelete.Id, notebookIdToMoveTo);

            ////// Await each update task as it completes
            ////await foreach (var updateTask in updateTasks)
            ////{
            ////    await updateTask;
            ////}

            // Delete the notebook
            await _notebookService.DeleteNotebook(
                notebook: notebookToDelete,
                permanentlyDeleteNotes: permanentlyDelete,
                newNotebookId: notebookIdToMoveTo
            );
        }

        public async Task<Notebook> GetNotebook(string notebookId)
        {
            return await _notebookService.GetNotebookById(notebookId);
        }

        /// <summary>
        /// The notebook and the ones it is in, from the top level down. Empty when there is no such notebook.
        /// </summary>
        public async Task<IList<Notebook>> GetPath(string notebookId)
        {
            return await _notebookService.GetNotebookBreadCrumb(await _notebookService.GetNotebookById(notebookId));
        }

        /// <summary>
        /// The names of a notebook and the ones it is in, such as "Shopping / Target", by notebook id
        /// </summary>
        public async Task<IDictionary<string, string>> GetPathNames()
        {
            return (await _memoryCache.GetOrCreateAsync(GetKey(CacheKeys.PATH_NAMES), async _ =>
            {
                var notebooks = await GetNotebooks();
                return notebooks.ToDictionary(
                    x => x.Id,
                    x => string.Join(" / ", _notebookService.GetNotebookBreadCrumb(x, notebooks).Select(y => y.Name)));
            }))!;
        }

        public async Task<int> GetPinnedNotebookCount()
        {
            return await _noteService.GetPinnedNoteCountAsync();
        }

        public async Task<Notebook> CreateNotebook(NotebookCreateModel model)
        {
            var entity = model.ToEntity();
            await _notebookService.InsertNotebook(entity);
            return entity;
        }

        public async Task<Notebook> UpdateNotebook(Notebook notebook)
        {
            await _notebookService.UpdateNotebook(notebook);
            return notebook;
        }

        /// <summary>
        /// For a change of the settings, which are for all users
        /// </summary>
        public void ClearCacheOfEveryone()
        {
            ClearCache();
            _ = Interlocked.Increment(ref _version);
        }

        public void ClearCache()
        {
            _memoryCache.Remove(GetKey(CacheKeys.NOTEBOOKS));
            _memoryCache.Remove(GetKey(CacheKeys.HIERARCHY));
            _memoryCache.Remove(GetKey(CacheKeys.SELECT_LIST));
            _memoryCache.Remove(GetKey(CacheKeys.PATH_NAMES));
        }
    }
}
