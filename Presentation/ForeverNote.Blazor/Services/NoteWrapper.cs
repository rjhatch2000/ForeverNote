using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Models.Extensions;
using ForeverNote.Core.Models.Notes;
using ForeverNote.Services.Notes;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Newtonsoft.Json;

namespace ForeverNote.Blazor.Services
{
    public class NoteWrapper
    {
        ////private readonly AppState _appState;
        private readonly INoteService _noteService;

        public NoteWrapper(
            ////AppState appState,
            INoteService noteService
        )
        {
            ////_appState = appState;
            _noteService = noteService;
        }

        public async Task<IList<NoteCardModel>> GetNoteCards(
            string notebookId,
            bool isRecursive, //TODO: Make this a default
            eNoteOrderBy orderBy //TODO: Make this a default
        )
        {
            var notes = await _noteService.GetNotesByNotebook(
                notebookId,
                isRecursive,
                eNoteOrderBy.UpdatedDateDescending
            );

            var noteCards = notes.Select(x => x.ToListModel()).ToList();

            return noteCards;
        }

        public async Task<IList<NoteCardModel>> GetPinnedNoteCards(
            //eNoteOrderBy orderBy //TODO: Make this a default
        )
        {
            var notes = await _noteService.GetPinnedNotes(
                eNoteOrderBy.UpdatedDateDescending
            );

            var noteCards = notes.Select(x => x.ToListModel()).ToList();

            return noteCards;
        }

        public async Task<Note> GetNote(string noteId)
        {
            if (string.IsNullOrEmpty(noteId))
                return null;

            var note = await _noteService.GetNoteById(noteId, true);

            return note;
        }

        public async Task SoftDeleteNote(string noteId)
        {
            var note = await _noteService.GetNoteById(noteId);
            note.IsDeleted = true;

            await _noteService.UpdateNoteAsync(note, false);

            ////await _appState.UpdateNotebooksAsync(true);
        }

        public async Task DeleteNote(string noteId)
        {
            var note = await _noteService.GetNoteById(noteId);
            await _noteService.DeleteNote(note);

            ////await _appState.UpdateNotebooksAsync(true);
        }

        public async Task<Note> CreateNote(NoteCreateModel model)
        {
            var entity = model.ToEntity();
            //TODO: If the notebook id is null/empty, assign to "Inbox" (aka, the default)
            await _noteService.InsertNoteAsync(entity);

            ////await _appState.UpdateNotebooksAsync(false);
         
            // Return the note
            return entity;
        }

        public async Task<Note> SaveNote(Note note, bool updateUpdatedOnField = true)
        {
            await _noteService.UpdateNoteAsync(note, updateUpdatedOnField: updateUpdatedOnField);

            return note;
        }
    }
}
