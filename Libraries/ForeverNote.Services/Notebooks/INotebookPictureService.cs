using ForeverNote.Core.Domain.Media;
using ForeverNote.Core.Domain.Notebooks;
using System.Threading.Tasks;

namespace ForeverNote.Services.Notebooks
{
    /// <summary>
    /// The picture of a notebook: a small square one, that is only stored in the database
    /// </summary>
    public interface INotebookPictureService
    {
        /// <summary>
        /// Makes a small square picture of the image, and gives it to the notebook instead of the one it has
        /// </summary>
        /// <returns>False when the content isn't an image that can be read. The notebook keeps its picture then.</returns>
        Task<bool> SetPicture(Notebook notebook, byte[] content);

        /// <summary>
        /// Gets the picture of the notebook, or null when it has none
        /// </summary>
        Task<Picture> GetPicture(Notebook notebook);

        /// <summary>
        /// Deletes the picture of the notebook
        /// </summary>
        Task RemovePicture(Notebook notebook);
    }
}
