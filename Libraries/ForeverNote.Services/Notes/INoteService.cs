using ForeverNote.Core;
using ForeverNote.Core.Domain.Catalog;
using ForeverNote.Core.Domain.Notes;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ForeverNote.Services.Notes
{
    /// <summary>
    /// Note service
    /// </summary>
    public partial interface INoteService
    {
        #region Notes

        /// <summary>
        /// Delete a note
        /// </summary>
        /// <param name="note">Note</param>
        Task DeleteNote(Note note);

        /// <summary>
        /// Gets all notes displayed on the home page
        /// </summary>
        /// <returns>Notes</returns>
        Task<IList<string>> GetAllNotesDisplayedOnHomePage();

        /////// <summary>
        /////// Gets recommended notes for user roles
        /////// </summary>
        /////// <returns>Notes</returns>
        ////Task<IList<Note>> GetSuggestedNotes(string[] userTagIds);

        /// <summary>
        /// Gets note
        /// </summary>
        /// <param name="noteId">Note identifier</param>
        /// <param name="fromDB">get data from db (not from cache)</param>
        /// <returns>Note</returns>
        Task<Note> GetNoteById(string noteId, bool isDeleted = false, bool fromDB = false);

        /// <summary>
        /// Gets note from note or note deleted
        /// </summary>
        /// <param name="noteId">Note identifier</param>
        /// <returns>Note</returns>
        Task<Note> GetNoteByIdIncludeArch(string noteId);

        /// <summary>
        /// Gets notes by identifier
        /// </summary>
        /// <param name="noteIds">Note identifiers</param>
        /// <returns>Notes</returns>
        Task<IList<Note>> GetNotesByIds(string[] noteIds);

        /// <summary>
        /// Gets notes in a notebook
        /// </summary>
        /// <param name="notebookId"></param>
        /// <returns></returns>
        Task<IList<Note>> GetNotesByNotebook(
            string notebookId,
            bool isRecursive = true,
            eNoteOrderBy orderBy = eNoteOrderBy.UpdatedDateDescending,
            bool showDeleted = false
        );

        /// <summary>
        /// Gets Pinned notes across all notebooks
        /// </summary>
        /// <param name="orderBy"></param>
        /// <returns></returns>
        Task<IList<Note>> GetPinnedNotes(
            eNoteOrderBy orderBy = eNoteOrderBy.UpdatedDateDescending
        );

        /// <summary>
        /// Gets Pinned note count across all notebooks
        /// </summary>
        /// <returns></returns>
        Task<int> GetPinnedNoteCountAsync();

        /// <summary>
        /// Gets the notes that have a checklist, except the ones in the trash
        /// </summary>
        Task<IList<Note>> GetNotesWithChecklist(eNoteOrderBy orderBy = eNoteOrderBy.UpdatedDateDescending);

        /// <summary>
        /// Counts the checklist items that aren't checked, in all notes that aren't in the trash
        /// </summary>
        Task<int> GetOpenTaskCountAsync();

        /// <summary>
        /// Gets all notes, in any notebook or none, except the ones in the trash
        /// </summary>
        Task<IList<Note>> GetAllNotes(eNoteOrderBy orderBy = eNoteOrderBy.UpdatedDateDescending);

        /// <summary>
        /// Gets the number of notes, except the ones in the trash
        /// </summary>
        Task<int> GetNoteCountAsync();

        /// <summary>
        /// Gets the notes that were opened or changed last
        /// </summary>
        Task<IList<Note>> GetRecentNotes(int count = 20);

        /// <summary>
        /// Gets the notes that contain all of the terms in their title, text or tags, except the ones in the trash.
        /// Notes with all of the terms in the title come first, then the ones that were changed last.
        /// </summary>
        /// <param name="terms">See <see cref="NoteSearchTerms.Parse"/></param>
        Task<IList<Note>> SearchNotes(IList<string> terms);

        /// <summary>
        /// Gets the tags in use, by name, with the number of notes that have them. Notes in the trash don't count.
        /// </summary>
        /// <param name="ignoreNoteId">Leave out this note</param>
        Task<IList<NoteTag>> GetTagsInUse(string ignoreNoteId = null);

        /// <summary>
        /// Gets the notes with a tag (in upper or lower case), except the ones in the trash
        /// </summary>
        Task<IList<Note>> GetNotesByTag(string tag, eNoteOrderBy orderBy = eNoteOrderBy.UpdatedDateDescending);

        /// <summary>
        /// Replaces the tags of the note, without saving it. A tag that other notes have too keeps their spelling.
        /// </summary>
        /// <param name="note">Note</param>
        /// <param name="tags">Tags separated by commas</param>
        Task SetTags(Note note, string tags);

        /// <summary>
        /// Remembers that the note was opened just now
        /// </summary>
        Task UpdateLastViewedAsync(Note note);

        /// <summary>
        /// Pins or unpins the note. This doesn't count as changing it.
        /// </summary>
        Task SetPinnedAsync(Note note, bool isPinned);

        /// <summary>
        /// Inserts a note
        /// </summary>
        /// <param name="note">Note</param>
        Task InsertNoteAsync(Note note);

        /// <summary>
        /// Updates the note
        /// </summary>
        /// <param name="note">Note</param>
        Task UpdateNoteAsync(Note note, bool updateUpdatedOnField = true);

        /////// <summary>
        /////// Updates most view on the note
        /////// </summary>
        /////// <param name="noteId">NoteId</param>
        /////// <param name="qty">Count</param>
        ////Task UpdateMostView(string noteId, int qty);

        /// <summary>
        /// Get (visible) note count in certain notebook
        /// </summary>
        /// <param name="notebookId">Notebook identifier</param>
        /// <param name="isRecursive">Whether the count is including child notebooks</param>
        /// <returns>Note count</returns>
        int GetNotebookNoteCount(string notebookId = null, bool isRecursive = true);

        /// <summary>
        /// Search notes
        /// </summary>
        /// <param name="pageIndex">Page index</param>
        /// <param name="pageSize">Page size</param>
        /// <param name="notebookIds">Notebook identifiers</param>
        /// <param name="featuredNotes">A value indicating whether loaded notes are marked as featured (relates only to notebooks and manufacturers). 0 to load featured notes only, 1 to load not featured notes only, null to load all notes</param>
        /// <param name="noteTag">Note tag name; "" to load all records</param>
        /// <param name="keywords">Keywords</param>
        /// <param name="searchDescriptions">A value indicating whether to search by a specified "keyword" in note descriptions</param>
        /// <param name="searchNoteTags">A value indicating whether to search by a specified "keyword" in note tags</param>
        /// <param name="languageId">Language identifier (search for text searching)</param>
        /// <param name="orderBy">Order by</param>
        /// null - process "Published" property according to "showHidden" parameter
        /// true - load only "Published" notes
        /// false - load only "Unpublished" notes
        /// </param>
        /// <returns>Notes</returns>
        Task<(IPagedList<Note> notes, IList<string> filterableSpecificationAttributeOptionIds)> SearchNotesAsync(
            int pageIndex = 0,
            int pageSize = int.MaxValue,
            IList<string> notebookIds = null,
            bool markedAsNewOnly = false,
            bool? featuredNotes = null,
            string noteTag = "",
            string keywords = null,
            bool searchDescriptions = false,
            bool searchNoteTags = false,
            string languageId = "",
            NoteSortingEnum orderBy = NoteSortingEnum.Position
        );

        /// <summary>
        /// Update Interval properties
        /// </summary>
        /// <param name="noteId">Note Id</param>
        /// <param name="Interval">Interval</param>
        /// <param name="IntervalUnit">Interval unit</param>
        /// <param name="includeBothDates">Include both dates</param>
        Task UpdateIntervalPropertiesAsync(string noteId, int interval, IntervalUnit intervalUnit, bool includeBothDates);

        #endregion

        ////#region Note Tags

        /////// <summary>
        /////// Inserts a note tags
        /////// </summary>
        /////// <param name="noteTag">Note Tag</param>
        ////Task InsertNoteTag(NoteTag noteTag);

        /////// <summary>
        /////// Delete a note tags
        /////// </summary>
        /////// <param name="noteTag">Note Tag</param>
        ////Task DeleteNoteTag(NoteTag noteTag);

        ////#endregion

        #region Note pictures

        /// <summary>
        /// Inserts a note picture
        /// </summary>
        /// <param name="notePicture">Note picture</param>
        /// <param name="noteId">Note ident</param>
        Task InsertNotePicture(NotePicture notePicture, string noteId);

        /// <summary>
        /// Updates a note picture
        /// </summary>
        /// <param name="notePicture">Note picture</param>
        /// <param name="noteId">Note ident</param>
        Task UpdateNotePicture(NotePicture notePicture, string noteId);

        /// <summary>
        /// Deletes a note picture
        /// </summary>
        /// <param name="notePicture">Note picture</param>
        /// <param name="noteId">Note ident</param>
        Task DeleteNotePicture(NotePicture notePicture, string noteId);

        #endregion
    }
}
