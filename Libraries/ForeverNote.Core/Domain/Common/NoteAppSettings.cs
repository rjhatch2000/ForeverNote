using ForeverNote.Core.Configuration;

namespace ForeverNote.Core.Domain.Common
{
    /// <summary>
    /// The options on the Settings page
    /// </summary>
    public class NoteAppSettings : ISettings
    {
        /// <summary>
        /// Gets or sets the name in the menu and in the title of every page
        /// </summary>
        public string AppName { get; set; } = "Forever Note";

        /// <summary>
        /// Gets or sets a value indicating whether a notebook also shows and counts the notes of the notebooks inside it
        /// </summary>
        public bool ShowNotesOfNotebooksInside { get; set; } = true;

        /// <summary>
        /// Gets or sets the size of the largest image that can be added to a note
        /// </summary>
        public int MaxImageMegabytes { get; set; } = 20;

        /// <summary>
        /// Gets or sets the height in pixels of the images below a note
        /// </summary>
        public int ImageHeight { get; set; } = 140;
    }
}
