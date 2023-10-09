using ForeverNote.API.Factories.Notebooks;
using ForeverNote.Core.Domain.Notebooks;
using ForeverNote.Core.Models.Extensions;
using ForeverNote.Core.Models.Notebooks;
using ForeverNote.Services.Notebooks;
using ForeverNote.Services.Notes;
using Microsoft.Extensions.Caching.Memory;

namespace ForeverNote.Blazor.Services
{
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

        public async Task<IList<KeyValuePair<string, string>>> GetNotebookSelectList()
        {
            var notebooks = await _memoryCache.GetOrCreateAsync<IList<KeyValuePair<string, string>>>(
                key: CacheKeys.SELECT_LIST,
                factory: async (cacheEntry) =>
                {
                    var kvp = new List<KeyValuePair<string, string>>();
                    var notebookHiearchy = await GetNotebookHierarchy();

                    kvp.Add(new KeyValuePair<string, string>("", "{root}"));

                    async Task AppendKVP(IList<NotebookListModel> currentLevelNotebooks, string prefix)
                    {
                        foreach (var n in currentLevelNotebooks)
                        {
                            kvp.Add(new KeyValuePair<string, string>(n.Id, $"{prefix}{n.Name}"));
                            if (n.Children != null && n.Children.Count > 0)
                            {
                                await AppendKVP(n.Children, $"{prefix}&nbsp;&nbsp;"); //TODO: Make this "space" configurable...
                            }
                        }
                    }

                    await AppendKVP(notebookHiearchy, "");

                    return kvp;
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

        public async Task<Notebook> GetNotebook(string notebookId)
        {
            return await _notebookService.GetNotebookById(notebookId);
        }

        public async Task<int> GetPinnedNotebookCount()
        {
            return await _noteService.GetPinnedNoteCount();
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
