using ForeverNote.Core.Domain.Notes;
using ForeverNote.Services.Authentication;
using ForeverNote.Services.Common;
using ForeverNote.Services.Notes;

namespace ForeverNote.MVC.Factories
{
    /// <summary>
    /// The note that can be edited on the Home page. It is a normal note; which one it is, is stored with the user.
    /// </summary>
    public class ScratchpadSetting
    {
        private const string ATTRIBUTE = "ScratchpadNoteId";
        private const string TITLE = "Scratchpad";

        private readonly IGenericAttributeService _genericAttributeService;
        private readonly IForeverNoteAuthenticationService _authenticationService;
        private readonly INoteService _noteService;
        private readonly NoteEditTracker _noteEditTracker;

        public ScratchpadSetting(
            IGenericAttributeService genericAttributeService,
            IForeverNoteAuthenticationService authenticationService,
            INoteService noteService,
            NoteEditTracker noteEditTracker
        )
        {
            _genericAttributeService = genericAttributeService;
            _authenticationService = authenticationService;
            _noteService = noteService;
            _noteEditTracker = noteEditTracker;
        }

        /// <returns>Null when there is none, or when it is in the trash</returns>
        public async Task<Note?> Get()
        {
            var user = await _authenticationService.GetAuthenticatedUser();
            if (user == null)
                return null;

            var noteId = await _genericAttributeService.GetAttributesForEntity<string>(user, ATTRIBUTE);
            if (string.IsNullOrEmpty(noteId))
                return null;

            var note = await _noteService.GetNoteById(noteId, fromDB: true);
            return note?.IsDeleted == false ? note : null;
        }

        /// <summary>
        /// Takes the note with the name Scratchpad, for example after an import, or else makes one
        /// </summary>
        public async Task Create()
        {
            // Two clicks shouldn't make two notes
            using var _ = await _noteEditTracker.Lock(ATTRIBUTE);

            var user = await _authenticationService.GetAuthenticatedUser();
            if (user == null || await Get() != null)
                return;

            var note = (await _noteService.GetAllNotes())
                .FirstOrDefault(x => string.Equals(x.Title?.Trim(), TITLE, StringComparison.OrdinalIgnoreCase));
            if (note == null)
            {
                note = new Note { Title = TITLE };
                await _noteService.InsertNoteAsync(note);
            }
            await _genericAttributeService.SaveAttribute(user, ATTRIBUTE, note.Id);
        }

        /// <summary>
        /// Another note, for example the one of an import
        /// </summary>
        public async Task Set(string noteId)
        {
            var user = await _authenticationService.GetAuthenticatedUser();
            if (user != null)
                await _genericAttributeService.SaveAttribute(user, ATTRIBUTE, noteId);
        }
    }
}
