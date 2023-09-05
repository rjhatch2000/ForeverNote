using ForeverNote.Core.Domain.Notes;
using System;
using System.Linq;

namespace ForeverNote.Services.Notes
{
    /// <summary>
    /// Extensions
    /// </summary>
    public static class NoteExtensions
    {
        /// <summary>
        /// Indicates whether a note tag exists
        /// </summary>
        /// <param name="note">Note</param>
        /// <param name="noteTagId">Note tag identifier</param>
        /// <returns>Result</returns>
        public static bool NoteTagExists(this Note note,
            string noteTagName)
        {
            if (note == null)
                throw new ArgumentNullException("note");

            bool result = note.NoteTags.FirstOrDefault(pt => pt == noteTagName) != null;
            return result;
        }

        public static IQueryable<Note> Sort(this IQueryable<Note> notes, eNoteOrderBy orderBy = eNoteOrderBy.UpdatedDateDescending)
        {
            switch(orderBy)
            {
                case eNoteOrderBy.CreatedDateAscending:
                    return notes.OrderBy(n => n.CreatedOnUtc);
                case eNoteOrderBy.CreatedDateDescending:
                    return notes.OrderByDescending(n => n.CreatedOnUtc);
                case eNoteOrderBy.DisplayOrderAscending:
                    return notes.OrderBy(n => n.DisplayOrder);
                case eNoteOrderBy.DisplayOrderDescending:
                    return notes.OrderByDescending(n => n.DisplayOrder);
                case eNoteOrderBy.LastViewedOnAscending:
                    return notes.OrderBy(n => n.LastViewedOn);
                case eNoteOrderBy.LastViewedOnDescending:
                    return notes.OrderByDescending(n => n.LastViewedOn);
                case eNoteOrderBy.TitleAscending:
                    return notes.OrderBy(n => n.Title);
                case eNoteOrderBy.TitleDescending:
                    return notes.OrderByDescending(n => n.Title);
                case eNoteOrderBy.UpdatedDateAscending:
                    return notes.OrderBy(n => n.UpdatedOnUtc);
                case eNoteOrderBy.UpdatedDateDescending:
                default:
                    return notes.OrderByDescending(n => n.UpdatedOnUtc);
            }
        }
    }
}
