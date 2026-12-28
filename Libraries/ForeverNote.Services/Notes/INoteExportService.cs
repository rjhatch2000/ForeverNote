using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace ForeverNote.Services.Notes
{
    /// <summary>
    /// Exports the notes as files that can be read without the app, and loaded back in with INoteImportService
    /// </summary>
    public interface INoteExportService
    {
        /// <summary>
        /// Writes a ZIP file with a folder per notebook, a web page per note and per project, their images, an index, and the data to import.
        /// What is in the trash is left out.
        /// </summary>
        /// <param name="settings">Goes in the data as it is</param>
        Task Export(Stream output, NoteExportData.SettingsData settings, CancellationToken cancellationToken = default);
    }
}
