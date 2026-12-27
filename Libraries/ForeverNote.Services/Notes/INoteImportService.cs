using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace ForeverNote.Services.Notes
{
    /// <summary>
    /// Loads an export back in
    /// </summary>
    public interface INoteImportService
    {
        /// <summary>
        /// Adds the notebooks, notes, images, recordings and files of an export that aren't in the app yet. What is in the app never
        /// changes. When something goes wrong, nothing is added.
        /// </summary>
        /// <param name="input">The ZIP file, a stream that can seek</param>
        /// <exception cref="NoteImportException">The file can't be used; the message is for the user</exception>
        Task<NoteImportResult> Import(Stream input, CancellationToken cancellationToken = default);
    }

    public class NoteImportResult
    {
        public int NotebooksAdded { get; set; }
        public int NotesAdded { get; set; }
        public int ImagesAdded { get; set; }
        /// <summary>Notes that already were in the app, apart from the ones in the trash</summary>
        public int NotesSkipped { get; set; }
        public int NotesInTrash { get; set; }
        /// <summary>Images that aren't in the ZIP file, or that browsers can't show</summary>
        public int ImagesMissing { get; set; }
        public int RecordingsAdded { get; set; }
        /// <summary>Recordings that aren't in the ZIP file, or that browsers can't play</summary>
        public int RecordingsMissing { get; set; }
        public int FilesAdded { get; set; }
        /// <summary>Files that aren't in the ZIP file, or that are too large</summary>
        public int FilesMissing { get; set; }
    }

    public class NoteImportException : Exception
    {
        public NoteImportException(string message, Exception innerException = null) : base(message, innerException)
        {
        }
    }
}
