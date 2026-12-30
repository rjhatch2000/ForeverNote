using ForeverNote.Core.Domain.Common;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Notes;

namespace ForeverNote.MVC.Factories
{
    /// <summary>
    /// The cards of a list of notes: the first ones for a page, and the next ones for note-list.js
    /// </summary>
    public class NoteCardsFactory
    {
        private readonly INoteService _noteService;
        private readonly NoteSortSetting _noteSortSetting;
        private readonly NoteAppSettings _noteAppSettings;

        public NoteCardsFactory(INoteService noteService, NoteSortSetting noteSortSetting, NoteAppSettings noteAppSettings)
        {
            _noteService = noteService;
            _noteSortSetting = noteSortSetting;
            _noteAppSettings = noteAppSettings;
        }

        /// <param name="value">See <see cref="NoteListKind"/></param>
        /// <param name="activeNoteId">The note that is open next to the cards</param>
        /// <param name="loadedIds">Null for the first ones</param>
        public async Task<NoteCardsViewModel> Get(NoteListKind kind, string? value = null, string? activeNoteId = null, IEnumerable<string>? loadedIds = null)
        {
            var page = await _noteService.GetPage(
                new NoteList(kind, value, await _noteSortSetting.Get(), _noteAppSettings.ShowNotesOfNotebooksInside),
                loadedIds,
                includedId: loadedIds == null ? activeNoteId : null);
            return new NoteCardsViewModel
            {
                NotebookUrlPrefix = kind switch
                {
                    NoteListKind.Notebook => $"/Notebooks/notebook/{value}",
                    NoteListKind.Pinned => "/Pinned",
                    NoteListKind.Trash => "/trash",
                    _ => "/notes/note",
                },
                NotebookId = kind == NoteListKind.Notebook ? value : null,
                CanPin = kind != NoteListKind.Trash,
                NoteWidth = activeNoteId == null ? "col-md-3" : "col-md-12",
                ActiveNoteId = activeNoteId,
                Notes = page.Notes,
                Total = page.Total,
                More = page.HasMore ? new MoreNotesViewModel(kind, value, activeNoteId) : null,
            };
        }
    }
}
