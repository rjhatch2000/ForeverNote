using ForeverNote.Core.Domain.Notes;
using System.Collections.Generic;

namespace ForeverNote.Services.Notes
{
    public enum NoteListKind
    {
        All,
        /// <summary>The ones that were opened or changed last</summary>
        Recent,
        /// <summary>The value is the id of the notebook</summary>
        Notebook,
        Pinned,
        /// <summary>The value is the tag, in upper or lower case</summary>
        Tag,
        /// <summary>The value is what the user typed, see <see cref="NoteSearchTerms.Parse"/></summary>
        Search,
        Trash,
    }

    /// <summary>
    /// Which notes, and in which order. Recent, Search and Trash have an order of their own.
    /// </summary>
    /// <param name="IsRecursive">Whether a notebook also has the notes of the notebooks inside</param>
    public record NoteList(NoteListKind Kind, string Value = null, eNoteOrderBy OrderBy = eNoteOrderBy.UpdatedDateDescending, bool IsRecursive = true);

    /// <param name="Total">The number of notes in the whole list</param>
    public record NotePage(IList<Note> Notes, int Total, bool HasMore);
}
