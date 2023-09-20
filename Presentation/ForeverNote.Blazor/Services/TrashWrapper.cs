using ForeverNote.Core.Models.Extensions;
using ForeverNote.Core.Models.Notes;
using ForeverNote.Services.Notes;
using MassTransit.Initializers;

namespace ForeverNote.Blazor.Services
{
    public class TrashWrapper
    {
        private readonly ITrashService _trashService;

        public TrashWrapper(
            ITrashService trashService
        )
        {
            _trashService = trashService;
        }

        public async Task<IList<NoteCardModel>> GetNoteCards()
        {
            var notes = await _trashService.GetNotes();
            var cards = notes.Select(n => n.ToListModel()).ToList();
            return cards;
        }

        public async Task<int> GetCount()
        {
            return await _trashService.GetNoteCount();
        }
    }
}
