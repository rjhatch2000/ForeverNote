using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Infrastructure;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace ForeverNote.Services.Notes
{
    /// <summary>
    /// Extensions
    /// </summary>
    public static class NoteExtensions
    {
        //TODO: upon saving a note's properties (via extensions), I should ALSO update the timestamp... or at least have the option to update it, yeah?

        #region Delete

        /// <summary>
        /// Delete the note (Hard Delete)
        /// </summary>
        /// <param name="note">Note</param>
        /// <returns>Result</returns>
        public static async Task DeleteAsync(
            this Note note
        )
        {
            if (note == null)
                throw new ArgumentNullException(nameof(note));

            var noteService = EngineContext.Current.Resolve<INoteService>();

            await noteService.DeleteNote(note);
        }

        #endregion

        /// <summary>
        /// Indicates whether a note tag exists
        /// </summary>
        /// <param name="note">Note</param>
        /// <param name="noteTagName">Note tag identifier</param>
        /// <returns>Result</returns>
        public static bool NoteTagExists(
            this Note note,
            string noteTagName
        )
        {
            if (note == null)
                throw new ArgumentNullException(nameof(note));

            var result = note.NoteTags.FirstOrDefault(pt => pt == noteTagName) != null;
            return result;
        }

        #region Soft Delete

        /// <summary>
        /// Mark the note as deleted (Soft Delete)
        /// </summary>
        /// <param name="note">Note</param>
        /// <returns>Result</returns>
        public static async Task SoftDeleteAsync(
            this Note note
        )
        {
            if (note == null)
                throw new ArgumentNullException(nameof(note));

            var noteRepository = EngineContext.Current.Resolve<IRepository<Note>>();

            await noteRepository
                .UpdateField(
                    id: note.Id,
                    expression: x => x.IsDeleted,
                    value: true)
                ;
        }

        #endregion

        #region Sort

        public static IQueryable<Note> Sort(
            this IQueryable<Note> notes,
            eNoteOrderBy orderBy = eNoteOrderBy.UpdatedDateDescending
        )
        {
            switch(orderBy)
            {
                case eNoteOrderBy.CreatedDateAscending:
                    return notes.OrderBy(n => n.CreatedOnUtc).ThenBy(n => n.Id);
                case eNoteOrderBy.CreatedDateDescending:
                    return notes.OrderByDescending(n => n.CreatedOnUtc).ThenBy(n => n.Id);
                case eNoteOrderBy.DisplayOrderAscending:
                    return notes.OrderBy(n => n.DisplayOrder).ThenBy(n => n.Id);
                case eNoteOrderBy.DisplayOrderDescending:
                    return notes.OrderByDescending(n => n.DisplayOrder).ThenBy(n => n.Id);
                case eNoteOrderBy.LastViewedOnAscending:
                    return notes.OrderBy(n => n.LastViewedOn).ThenBy(n => n.Id);
                case eNoteOrderBy.LastViewedOnDescending:
                    return notes.OrderByDescending(n => n.LastViewedOn).ThenBy(n => n.Id);
                case eNoteOrderBy.TitleAscending:
                    return notes.OrderBy(n => n.Title).ThenBy(n => n.Id);
                case eNoteOrderBy.TitleDescending:
                    return notes.OrderByDescending(n => n.Title).ThenBy(n => n.Id);
                case eNoteOrderBy.UpdatedDateAscending:
                    return notes.OrderBy(n => n.UpdatedOnUtc).ThenBy(n => n.Id);
                case eNoteOrderBy.UpdatedDateDescending:
                default:
                    return notes.OrderByDescending(n => n.UpdatedOnUtc).ThenBy(n => n.Id);
            }
        }

        #endregion

        #region Soft Delete

        /// <summary>
        /// Mark the note as not deleted (Soft Delete)
        /// </summary>
        /// <param name="note">Note</param>
        /// <returns>Result</returns>
        public static async Task UnDeleteAsync(
            this Note note
        )
        {
            if (note == null)
                throw new ArgumentNullException(nameof(note));

            var noteRepository = EngineContext.Current.Resolve<IRepository<Note>>();

            await noteRepository
                .UpdateField(
                    id: note.Id,
                    expression: x => x.IsDeleted,
                    value: false)
                ;
        }

        #endregion

        #region Soft Delete

        /// <summary>
        /// Toggles the Show On Homepage Pin status
        /// </summary>
        /// <param name="note">Note</param>
        /// <returns>Result</returns>
        public static async Task ToggleShowOnHomePageAsync(
            this Note note
        )
        {
            if (note == null)
                throw new ArgumentNullException(nameof(note));

            var noteRepository = EngineContext.Current.Resolve<IRepository<Note>>();

            note.ShowOnHomePage = !note.ShowOnHomePage;

            await noteRepository
                .UpdateField(
                    id: note.Id,
                    expression: x => x.ShowOnHomePage,
                    value: note.ShowOnHomePage)
                ;
        }

        #endregion

        #region Update Body

        /// <summary>
        /// Update the Note Body
        /// </summary>
        /// <param name="note">Note</param>
        /// <param name="newBody">The new body of the note (HTML)</param>
        /// <returns>Result</returns>
        public static async Task UpdateBodyAsync(
            this Note note,
            string newBody
        )
        {
            if (note == null)
                throw new ArgumentNullException(nameof(note));

            var noteService = EngineContext.Current.Resolve<INoteService>();

            note.Body = newBody;
            note.BodyIsHtml = true;
            await noteService.UpdateNoteAsync(note, updateUpdatedOnField: false);
        }

        #endregion

        #region Update Notebook

        /// <summary>
        /// Update the note's notebook
        /// </summary>
        /// <param name="note">Note</param>
        /// <param name="newNotebookId">The new notebook identifier of the note</param>
        /// <returns>Result</returns>
        public static async Task UpdateNotebookAsync(
            this Note note,
            string newNotebookId
        )
        {
            if (note == null)
                throw new ArgumentNullException(nameof(note));

            var noteRepository = EngineContext.Current.Resolve<IRepository<Note>>();
          
            await noteRepository
                .UpdateField(
                    id: note.Id,
                    expression: x => x.NotebookId,
                    value: newNotebookId)
                ;
        }

        #endregion

        #region Update Title

        /// <summary>
        /// Updates the note's title
        /// </summary>
        /// <param name="note">Note</param>
        /// <param name="newTitle">The new title of the note</param>
        /// <returns>Result</returns>
        public static async Task UpdateTitleAsync(
            this Note note,
            string newTitle
        )
        {
            if (note == null)
                throw new ArgumentNullException(nameof(note));

            var noteRepository = EngineContext.Current.Resolve<IRepository<Note>>();

            await noteRepository
                .UpdateField(
                    id: note.Id,
                    expression: x => x.Title,
                    value: newTitle)
                ;
        }

        #endregion
    }
}
