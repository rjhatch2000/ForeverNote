using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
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
        //TODO: Add methods here like "SoftDelete" or "UpdateTitle" or "UpdateBody" etc that will make the transactions smaller / more manageable...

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

        //TODO: Test...
        /// <summary>
        /// Mark the note as deleted (Soft Delete)
        /// </summary>
        /// <param name="note">Note</param>
        /// <returns>Result</returns>
        public static async Task SoftDeleteAsync(
            this Note note,
            IServiceProvider serviceProvider //TODO : Pull this out, and put into the body, yeah?
        )
        {
            if (note == null)
                throw new ArgumentNullException(nameof(note));

            await serviceProvider.GetRequiredService<IRepository<Note>>()
                .UpdateField(
                    id: note.Id,
                    expression: x => x.IsDeleted,
                    value: true)
                ;
        }

        public static IQueryable<Note> Sort(
            this IQueryable<Note> notes,
            eNoteOrderBy orderBy = eNoteOrderBy.UpdatedDateDescending
        )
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

        /// <summary>
        /// Mark the note as deleted (Soft Delete)
        /// </summary>
        /// <param name="note">Note</param>
        /// <param name="newBody">The new body of the note</param>
        /// <returns>Result</returns>
        public static async Task UpdateBodyAsync(
            this Note note,
            string newBody,
            IServiceProvider serviceProvider //TODO : Pull this out, and put into the body, yeah?
        )
        {
            if (note == null)
                throw new ArgumentNullException(nameof(note));

            await serviceProvider.GetRequiredService<IRepository<Note>>()
                .UpdateField(
                    id: note.Id,
                    expression: x => x.Body,
                    value: newBody)
                ;
        }

        /// <summary>
        /// Mark the note as deleted (Soft Delete)
        /// </summary>
        /// <param name="note">Note</param>
        /// <param name="newNotebookId">The new notebook identifier of the note</param>
        /// <returns>Result</returns>
        public static async Task UpdateNotebookAsync(
            this Note note,
            string newNotebookId,
            IServiceProvider serviceProvider //TODO : Pull this out, and put into the body, yeah?
        )
        {
            if (note == null)
                throw new ArgumentNullException(nameof(note));

            await serviceProvider.GetRequiredService<IRepository<Note>>()
                .UpdateField(
                    id: note.Id,
                    expression: x => x.NotebookId,
                    value: newNotebookId)
                ;
        }

        /// <summary>
        /// Mark the note as deleted (Soft Delete)
        /// </summary>
        /// <param name="note">Note</param>
        /// <param name="newTitle">The new title of the note</param>
        /// <returns>Result</returns>
        public static async Task UpdateTitleAsync(
            this Note note,
            string newTitle
            //IServiceProvider serviceProvider //TODO : Pull this out, and put into the body, yeah?
        )
        {
            if (note == null)
                throw new ArgumentNullException(nameof(note));

            var noteRepository = EngineContext.Current.Resolve<IRepository<Note>>();

            //await serviceProvider.GetRequiredService<IRepository<Note>>()
            await noteRepository
                .UpdateField(
                    id: note.Id,
                    expression: x => x.Title,
                    value: newTitle)
                ;
        }
    }
}
