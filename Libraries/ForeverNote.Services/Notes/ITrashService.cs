using ForeverNote.Core.Domain.Notes;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ForeverNote.Services.Notes
{
    /// <summary>
    /// Trash service
    /// </summary>
    public partial interface ITrashService
    {
        //TODO: May need to have page / pagecount
        /// <summary>
        /// Get all notes in trash
        /// </summary>
        /// <returns>Notes</returns>
        Task<IList<Note>> GetNotes();

        /// <summary>
        /// Get the count of notes in the trash
        /// </summary>
        Task<int> GetNoteCount();
    }
}
