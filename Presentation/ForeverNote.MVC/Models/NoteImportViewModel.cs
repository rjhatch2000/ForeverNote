using ForeverNote.Services.Notes;

namespace ForeverNote.MVC.Models
{
    public class NoteImportViewModel
    {
        /// <summary>The largest file that can be sent</summary>
        public int MaxMegabytes { get; set; }

        /// <summary>What was imported, null before that</summary>
        public NoteImportResult? Result { get; set; }

        /// <summary>Whether the settings of the file were asked for</summary>
        public bool WithSettings { get; set; }

        /// <summary>Why nothing was imported</summary>
        public string? Error { get; set; }
    }
}
