using ForeverNote.Core.Models.Extensions;
using ForeverNote.Core.Models.Notes;
using ForeverNote.Services.Notes;
using Newtonsoft.Json;
using System.Net.Http.Json;

namespace ForeverNote.Blazor.Services
{
    public class NoteService
    {
        private readonly HttpClient _httpClient;
        private readonly NotebookService _notebookService;

        public NoteService(
            HttpClient httpClient,
            NotebookService notebookService
        )
        {
            _httpClient = httpClient;
            _notebookService = notebookService;
        }

        public async Task<IList<NoteCardModel>> GetNoteCards(
            string notebookId,
            bool isRecursive, //TODO: Make this a default
            eNoteOrderBy orderBy //TODO: Make this a default
        )
        {
            //TODO: This method gets called when I select a notebook; it then gets called again when I select a note... this should not be called when displaying data; only when a note is updated...
            //var req = _httpClient
            var notes = await _httpClient.GetFromJsonAsync<NoteCardModel[]>($"api/Note/GetNoteCards?notebookId={notebookId}&isRecursive={isRecursive}&orderNotesBy={(int)orderBy}");

            return notes.ToList();
        }

        public async Task<ForeverNote.Core.Domain.Notes.Note> GetNote(string noteId)
        {
            if (string.IsNullOrEmpty(noteId))
                return null;

            //var req = _httpClient
            var note = await _httpClient
                .GetFromJsonAsync<ForeverNote.Core.Domain.Notes.Note>(
                    requestUri: $"api/Note/GetNoteById/{noteId}"
                );

            return note;
        }

        public async Task SoftDeleteNote(string noteId)
        {
            // Send the request, and get the response
            var newNoteResponse = await _httpClient
                .DeleteAsync(
                    requestUri: $"api/Note/SoftDeleteNote?key={noteId}"
                );

            _notebookService.ClearCache();
            //// Convert the response into a Note
            //var note = JsonConvert.DeserializeObject<ForeverNote.Core.Domain.Notes.Note>(await newNoteResponse.Content.ReadAsStringAsync());

            //// Return the note
            //return note;

        }

        public async Task DeleteNote(string noteId)
        {
            // Send the request, and get the response
            var newNoteResponse = await _httpClient
                .DeleteAsync(
                    requestUri: $"api/Note/DeleteNote?key={noteId}"
                );

            _notebookService.ClearCache();
            //// Convert the response into a Note
            //var note = JsonConvert.DeserializeObject<ForeverNote.Core.Domain.Notes.Note>(await newNoteResponse.Content.ReadAsStringAsync());

            //// Return the note
            //return note;

        }

        public async Task<ForeverNote.Core.Domain.Notes.Note> CreateNote(NoteCreateModel model)
        {
            // Send the request, and get the response
            var newNoteResponse = await _httpClient
                .PostAsJsonAsync(
                    requestUri: $"api/Note/CreateNote",
                    value: model
                );

            // Convert the response into a Note
            var note = JsonConvert.DeserializeObject< ForeverNote.Core.Domain.Notes.Note>( await newNoteResponse.Content.ReadAsStringAsync());

            _notebookService.ClearCache();
         
            // Return the note
            return note;
        }

        public async Task<ForeverNote.Core.Domain.Notes.Note> SaveNote(NoteUpdateModel model)
        {
            //if (string.IsNullOrEmpty(noteId))
            //    return null;

            //var req = _httpClient
            var noteResponse = await _httpClient
                .PutAsJsonAsync<NoteUpdateModel>(
                    requestUri: $"api/Note/UpdateNote",
                    value: model
                );
                ////.GetFromJsonAsync<ForeverNote.Core.Domain.Notes.Note>(
                ////    requestUri: $"api/Note/GetNoteById/{noteId}"
                ////);

            return model.ToEntity();
        }

        public async Task<ForeverNote.Core.Domain.Notes.Note> UpdateNotePinStatus(NoteUpdateModel model)
        {
            //if (string.IsNullOrEmpty(noteId))
            //    return null;

            //var req = _httpClient
            var noteResponse = await _httpClient
                .PutAsJsonAsync<NoteUpdateModel>(
                    requestUri: $"api/Note/UpdateNotePinStatus",
                    value: model
                );
            ////.GetFromJsonAsync<ForeverNote.Core.Domain.Notes.Note>(
            ////    requestUri: $"api/Note/GetNoteById/{noteId}"
            ////);

            return model.ToEntity();
        }
    }
}
