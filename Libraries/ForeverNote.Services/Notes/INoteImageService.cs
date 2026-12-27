using ForeverNote.Core.Domain.Media;
using ForeverNote.Core.Domain.Notes;
using System.Threading.Tasks;

namespace ForeverNote.Services.Notes
{
    /// <summary>
    /// The images of a note. They are only stored in the database, never as public files.
    /// </summary>
    public interface INoteImageService
    {
        /// <summary>
        /// Adds an image to the note
        /// </summary>
        /// <returns>False when it isn't an image that browsers can show (JPEG, PNG, GIF or WebP)</returns>
        Task<bool> AddImage(Note note, byte[] content, string fileName);

        /// <summary>
        /// Stores an image for a note that isn't stored itself yet, and adds it to that note
        /// </summary>
        /// <returns>False when it isn't an image that browsers can show</returns>
        Task<bool> AddImageToNewNote(Note note, byte[] content, string title, string description);

        /// <summary>
        /// Gets an image of the note, or null when the note doesn't have it
        /// </summary>
        Task<Picture> GetImage(Note note, string pictureId);

        /// <summary>
        /// Changes the title and the description of an image
        /// </summary>
        /// <returns>False when the note doesn't have the image</returns>
        Task<bool> UpdateImage(Note note, string pictureId, string title, string description);

        /// <summary>
        /// Deletes an image of the note
        /// </summary>
        Task RemoveImage(Note note, string pictureId);
    }
}
