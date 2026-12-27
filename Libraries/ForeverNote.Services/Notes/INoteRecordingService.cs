using ForeverNote.Core.Domain.Notes;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace ForeverNote.Services.Notes
{
    /// <summary>
    /// The sound recordings of a note
    /// </summary>
    public interface INoteRecordingService
    {
        /// <summary>
        /// The recordings of a note without their content, the oldest first
        /// </summary>
        Task<IList<NoteRecording>> GetRecordings(string noteId);

        /// <summary>
        /// A recording without its content, or null when the note doesn't have it
        /// </summary>
        Task<NoteRecording> GetRecording(string noteId, string recordingId);

        /// <returns>The content, or null when it is missing</returns>
        Task<Stream> Open(NoteRecording recording);

        /// <summary>
        /// The recordings of these notes that have one of the words in their title, without their content
        /// </summary>
        Task<IList<NoteRecording>> Search(IEnumerable<string> noteIds, IEnumerable<string> terms);

        /// <returns>False when the content isn't a recording that browsers make</returns>
        Task<bool> AddRecording(Note note, byte[] content, string title, int durationSeconds);

        /// <summary>
        /// For a note that isn't in the database yet
        /// </summary>
        /// <returns>False when the content isn't a recording that browsers make</returns>
        Task<bool> AddRecordingToNewNote(Note note, byte[] content, string title, int durationSeconds, DateTime createdOnUtc);

        /// <returns>False when the note doesn't have this recording</returns>
        Task<bool> RenameRecording(Note note, string recordingId, string title);

        Task RemoveRecording(Note note, string recordingId);
    }
}
