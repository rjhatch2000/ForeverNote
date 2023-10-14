using ForeverNote.Core.Configuration;

namespace ForeverNote.Core.Domain.Media
{
    public class MediaSettings : ISettings
    {
        ////public int AvatarPictureSize { get; set; }
        public int NoteThumbPictureSize { get; set; } = 415;
        public int NoteDetailsPictureSize { get; set; } = 800;
        public int NoteThumbPictureSizeOnNoteDetailsPage { get; set; } = 100;
        public int AssociatedNotePictureSize { get; set; } = 220;
        public int NotebookThumbPictureSize { get; set; } = 450;
        public int AutoCompleteSearchThumbPictureSize { get; set; } = 50;
        public int ImageSquarePictureSize { get; set; } = 32;
        public bool DefaultPictureZoomEnabled { get; set; } = true;

        public int MaximumImageSize { get; set; } = 1980;

        /////// <summary>
        /////// Geta or sets a default quality used for image generation
        /////// </summary>
        ////public int DefaultImageQuality { get; set; }

        /////// <summary>
        /////// Geta or sets a vaue indicating whether single (/content/images/thumbs/) or multiple (/content/images/thumbs/001/ and /content/images/thumbs/002/) directories will used for picture thumbs
        /////// </summary>
        ////public bool MultipleThumbDirectories { get; set; }

        public string AllowedFileTypes { get; set; } = ".gif, .jpg, .jpeg, .png, .bmp, .webp";
        public string StoreLocation { get; set; } = "/";

        /////// <summary>
        /////// Gets a value indicating whether the images should be stored in data base.
        /////// </summary>
        ////public bool StoreInDb { get; set; } = true;
        public string DefaultImageName { get; set; }
        public int ImageQuality { get; set; } = 100;
    }
}