using ForeverNote.Core.Domain.Notes;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace ForeverNote.Services.Notes
{
    /// <summary>
    /// The files of a note, apart from its images and recordings
    /// </summary>
    public interface INoteFileService
    {
        /// <summary>
        /// The files of a note without their content, the oldest first
        /// </summary>
        Task<IList<NoteFile>> GetFiles(string noteId);

        /// <summary>
        /// A file without its content, or null when the note doesn't have it
        /// </summary>
        Task<NoteFile> GetFile(string noteId, string fileId);

        /// <returns>The content, or null when it is missing</returns>
        Task<Stream> Open(NoteFile file);

        /// <summary>
        /// The files of these notes that have one of the words in their name, without their content
        /// </summary>
        Task<IList<NoteFile>> Search(IEnumerable<string> noteIds, IEnumerable<string> terms);

        Task AddFile(Note note, byte[] content, string name);

        /// <summary>
        /// For a note that isn't in the database yet
        /// </summary>
        Task AddFileToNewNote(Note note, byte[] content, string name, DateTime createdOnUtc);

        Task RemoveFile(Note note, string fileId);
    }
}
