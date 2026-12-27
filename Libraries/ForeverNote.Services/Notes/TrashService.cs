using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Notes;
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

        #endregion

        #region Ctor

        /// <summary>
        /// Ctor
        /// </summary>
        public TrashService(
            IRepository<Note> noteRepository
        )
        {
            _noteRepository = noteRepository;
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
    }
}
