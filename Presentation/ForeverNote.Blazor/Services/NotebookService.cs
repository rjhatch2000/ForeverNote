using ForeverNote.Core.Models.Extensions;
using ForeverNote.Core.Models.Notebooks;
//using ForeverNote.Core.Models.Notes;
using Microsoft.Extensions.Caching.Memory;
using Newtonsoft.Json;

namespace ForeverNote.Blazor.Services
{
    public class NotebookService
    {
        private static class CacheKeys
        {
            public const string NOTEBOOKS = "ForeverNote.Blazor.NotebookData.GetNotebooks";
            public const string HIERARCHY = "ForeverNote.Blazor.NotebookData.GetNotebookHierarchy";
            public const string SELECT_LIST = "ForeverNote.Blazor.NotebookData.GetNotebookSelectList";
        }

        private readonly HttpClient _httpClient;
        private readonly IMemoryCache _memoryCache;

        public NotebookService(
            HttpClient httpClient,
            IMemoryCache memoryCache
        )
        {
            _httpClient = httpClient;
            _memoryCache = memoryCache;
        }

        public async Task<IList<Core.Models.Notebooks.NotebookListModel>> GetNotebookHierarchy()
        {
            ////var notebooks = await _memoryCache.GetOrCreateAsync<IList<Core.Models.Notebooks.NotebookListModel>>(
            ////    key: CacheKeys.HIERARCHY,
            ////    factory: async (cacheEntry) =>
            ////    {
            ///
            try
            {
                Console.WriteLine("ATTN: Getting the notebook hierarchy...");
                var msg = await _httpClient.GetAsync("api/Notebook/GetNotebookHierarchy");
                Console.WriteLine("ATTN: Got the notebook hierarchy...");
                var msg2 = "";
            }
            catch(Exception e)
            {
                Console.WriteLine("ATTN: Error getting the notebook hierarchy...");
                Console.WriteLine(e.Message);
            }
            var notebooks = await _httpClient.GetFromJsonAsync<Core.Models.Notebooks.NotebookListModel[]>("api/Notebook/GetNotebookHierarchy");

                    return notebooks.ToList();
            ////    }
            ////);

            ////return notebooks;
        }

        public async Task<IList<KeyValuePair<string, string>>> GetNotebookSelectList()
        {
            ////var notebooks = await _memoryCache.GetOrCreateAsync<IList<KeyValuePair<string, string>>>(
            ////    key: CacheKeys.SELECT_LIST,
            ////    factory: async (cacheEntry) =>
            ////    {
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
                    //foreach (var n in notebookHiearchy)
                    //{
                    //    kvp.Add(new KeyValuePair<string, string>(n.Id, n.Name));
                    //}

                    return kvp;
            ////    }
            ////);

            ////return notebooks;
        }

        public async Task<IList<Core.Domain.Notebooks.Notebook>> GetNotebooks()
        {
            ////var notebooks = await _memoryCache.GetOrCreateAsync<IList<Core.Domain.Notebooks.Notebook>>(
            ////    key: CacheKeys.NOTEBOOKS,
            ////    factory: async (cacheEntry) =>
            ////    {
                    var notebooks = await _httpClient.GetFromJsonAsync<Core.Domain.Notebooks.Notebook[]>("api/Notebook/GetNotebooks");

                    return notebooks.ToList();
            ////    }
            ////);

            ////return notebooks;
        }

        public async Task<Core.Domain.Notebooks.Notebook> GetNotebook(string notebookId)
        {
            var notebook = await _httpClient.GetFromJsonAsync<Core.Domain.Notebooks.Notebook>($"api/Notebook/GetNotebookById/{notebookId}");

            return notebook;
        }

        public async Task<ForeverNote.Core.Domain.Notebooks.Notebook> CreateNotebook(NotebookCreateModel model)
        {
            // Send the request, and get the response
            var newNotebookResponse = await _httpClient
                .PostAsJsonAsync(
                    requestUri: $"api/Notebook/CreateNotebook",
                    value: model
                );

            // Convert the response into a Note
            var notebook = JsonConvert.DeserializeObject<ForeverNote.Core.Domain.Notebooks.Notebook>(await newNotebookResponse.Content.ReadAsStringAsync());

            ClearCache();

            // Return the note
            return notebook;
        }

        public async Task<ForeverNote.Core.Domain.Notebooks.Notebook> UpdateNotebook(NotebookUpdateModel model)
        {
            //if (string.IsNullOrEmpty(noteId))
            //    return null;

            //var req = _httpClient
            var noteResponse = await _httpClient
                .PutAsJsonAsync<NotebookUpdateModel>(
                    requestUri: $"api/Notebook/UpdateNotebook",
                    value: model
                );
            ////.GetFromJsonAsync<ForeverNote.Core.Domain.Notes.Note>(
            ////    requestUri: $"api/Note/GetNoteById/{noteId}"
            ////);

            ClearCache();

            return model.ToEntity();
        }

        public void ClearCache()
        {
            _memoryCache.Remove(CacheKeys.NOTEBOOKS);
            _memoryCache.Remove(CacheKeys.HIERARCHY);
            _memoryCache.Remove(CacheKeys.SELECT_LIST);
        }
    }
}
