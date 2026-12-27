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
        /// Writes a ZIP file with a folder per notebook, a web page per note, their images, an index, and the data to import.
        /// Notes in the trash are left out.
        /// </summary>
        Task Export(Stream output, CancellationToken cancellationToken = default);
    }
}
