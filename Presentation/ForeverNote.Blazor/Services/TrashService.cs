using ForeverNote.Core.Models.Notes;

namespace ForeverNote.Blazor.Services
{
    public class TrashService
    {
        private readonly HttpClient _httpClient;

        public TrashService(
            HttpClient httpClient
        )
        {
            _httpClient = httpClient;
        }

        public async Task<IList<NoteCardModel>> GetNoteCards()
        {
            //TODO: This method gets called when I select a notebook; it then gets called again when I select a note... this should not be called when displaying data; only when a note is updated...
            //var req = _httpClient
            var noteCards = await _httpClient.GetFromJsonAsync<NoteCardModel[]>($"api/Trash/GetNoteCards");

            return noteCards.ToList();
        }

        public async Task<int> GetCount()
        {
            // Send the request, and get the response
            var countResponse = await _httpClient
                .GetFromJsonAsync<int>(
                    requestUri: $"api/Trash/GetCount"
                );

            // Return the count
            return countResponse;

        }
    }
}
