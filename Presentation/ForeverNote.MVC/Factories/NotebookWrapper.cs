using ForeverNote.API.Factories.Notebooks;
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
        }

        private readonly IMemoryCache _memoryCache;
        private readonly INotebookService _notebookService;
        private readonly INotebookFactory _notebookFactory;
        private readonly INoteService _noteService;

        public NotebookWrapper(
            IMemoryCache memoryCache,
            INotebookService notebookService,
            INotebookFactory notebookFactory,
            INoteService noteService
        )
        {
            _memoryCache = memoryCache;
            _notebookService = notebookService;
            _notebookFactory = notebookFactory;
            _noteService = noteService;
        }

        public async Task<IList<NotebookListModel>> GetNotebookHierarchy()
        {
            var notebooks = await _memoryCache.GetOrCreateAsync(
                key: CacheKeys.HIERARCHY,
                factory: async (cacheEntry) =>
                {
                    var notebooks = await GetNotebooks();
                    var notebookList = _notebookFactory.GetNotebookHierarchy(notebooks);
                    return notebookList;
                }
            );

            return notebooks;
        }

        public async Task<IList<SelectListItem>> GetNotebookSelectList(
            string ignoreNotebookId = null
        )
        {
            if (ignoreNotebookId != null)
                _memoryCache.Remove(CacheKeys.SELECT_LIST);

            var notebooks = await _memoryCache.GetOrCreateAsync<IList<SelectListItem>>(
                key: CacheKeys.SELECT_LIST,
                factory: async (cacheEntry) =>
                {
                    var list = new List<SelectListItem>();
                    var notebookHiearchy = await GetNotebookHierarchy();

                    list.Add(new SelectListItem("{root}", ""));

                    async Task AppendKVP(IList<NotebookListModel> currentLevelNotebooks, string prefix)
                    {
                        foreach (var n in currentLevelNotebooks)
                        {
                            // If this is in the ignore list, then go to the next...
                            if (n.Id == ignoreNotebookId) continue;

                            list.Add(new SelectListItem($"{prefix}{n.Name}", n.Id));
                            if (n.Children != null && n.Children.Count > 0)
                            {
                                await AppendKVP(n.Children, $"{prefix}-"); //TODO: Make this "space" configurable...
                            }
                        }
                    }

                    await AppendKVP(notebookHiearchy, "");

                    return list;
                }
            );

            return notebooks;
        }

        public async Task<IList<Notebook>> GetNotebooks()
        {

            var notebooks = await _memoryCache.GetOrCreateAsync(
                key: CacheKeys.NOTEBOOKS,
                factory: async (cacheEntry) =>
                {
                    var notebooks = await _notebookService.GetAllNotebooks();
                    return notebooks;
                }
            );

            return notebooks;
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

        public void ClearCache()
        {
            _memoryCache.Remove(CacheKeys.NOTEBOOKS);
            _memoryCache.Remove(CacheKeys.HIERARCHY);
            _memoryCache.Remove(CacheKeys.SELECT_LIST);
        }
    }
}
