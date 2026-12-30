using ForeverNote.Core.Configuration;

namespace ForeverNote.Core.Domain.Media
{
    public class MediaSettings : ISettings
    {
        public int NoteThumbPictureSize { get; set; } = 415;
        public int NoteDetailsPictureSize { get; set; } = 800;
        public int NoteThumbPictureSizeOnNoteDetailsPage { get; set; } = 100;
        public int AssociatedNotePictureSize { get; set; } = 220;
        public int NotebookThumbPictureSize { get; set; } = 450;
        public int AutoCompleteSearchThumbPictureSize { get; set; } = 50;
        public int ImageSquarePictureSize { get; set; } = 32;
        public bool DefaultPictureZoomEnabled { get; set; } = true;
        public int MaximumImageSize { get; set; } = 1980;
        public string AllowedFileTypes { get; set; } = ".gif, .jpg, .jpeg, .png, .bmp, .webp";
        public string StoreLocation { get; set; } = "/";
        public string DefaultImageName { get; set; }
        public int ImageQuality { get; set; } = 100;
    }
}