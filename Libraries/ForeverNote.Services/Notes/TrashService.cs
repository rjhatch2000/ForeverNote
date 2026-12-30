using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Notes;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ForeverNote.Services.Notes
{
    /// <summary>
    /// Trash service
    /// </summary>
    public partial class TrashService : ITrashService
    {
        //TODO: Add Caching (?)

        #region Fields

        private readonly IRepository<Note> _noteRepository;
        private readonly INoteService _noteService;

        #endregion

        #region Ctor

        /// <summary>
        /// Ctor
        /// </summary>
        public TrashService(
            IRepository<Note> noteRepository,
            INoteService noteService
        )
        {
            _noteRepository = noteRepository;
            _noteService = noteService;
        }

        #endregion

        #region GetNotes

        public virtual async Task<IList<Note>> GetNotes()
        {
            var query = _noteRepository.Table
                .Where(n => n.IsDeleted)
                //moving a note to the trash counts as an update
                .OrderByDescending(n => n.UpdatedOnUtc);

            return query.ToList();
        }

        #endregion

        #region GetNoteCount

        public virtual async Task<int> GetNoteCount()
        {
            var query = _noteRepository.Table
                .Where(n => n.IsDeleted);

            return query.Count();
        }

        #endregion

        #region DeleteNotesFromBefore

        public virtual async Task DeleteNotesFromBefore(DateTime utc)
        {
            var ids = await _noteRepository.Table.Where(x => x.IsDeleted && x.DeletedOnUtc < utc).Select(x => x.Id).ToListAsync();
            foreach (var id in ids)
            {
                // It may have been restored in the meantime
                if (await _noteRepository.Table.FirstOrDefaultAsync(x => x.Id == id && x.IsDeleted && x.DeletedOnUtc < utc) is { } note)
                    await _noteService.DeleteNote(note);
            }
        }

        #endregion
    }
}
