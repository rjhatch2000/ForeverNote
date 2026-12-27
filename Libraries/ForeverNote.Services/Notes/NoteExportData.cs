using System;
using System.Collections.Generic;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace ForeverNote.Services.Notes
{
    /// <summary>
    /// The file in an export that the app can load back in
    /// </summary>
    public class NoteExportData
    {
        public const string FILE_NAME = "notes.json";
        public const string FORMAT = "ForeverNote";
        /// <summary>Raise this when older versions of the app can't read the file anymore</summary>
        public const int VERSION = 1;

        public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
        {
            WriteIndented = true,
            // It is a file, not part of a web page
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        public string Format { get; set; }
        public int Version { get; set; }
        public DateTime ExportedOnUtc { get; set; }
        public List<NotebookData> Notebooks { get; set; } = new();
        public List<NoteData> Notes { get; set; } = new();

        public class NotebookData
        {
            public string Id { get; set; }
            public string ParentId { get; set; }
            public string Name { get; set; }
            public string Description { get; set; }
            public bool IsInbox { get; set; }
            /// <summary>The path of the picture in the ZIP file, or null</summary>
            public string Picture { get; set; }
            public int DisplayOrder { get; set; }
            public DateTime CreatedOnUtc { get; set; }
            public DateTime UpdatedOnUtc { get; set; }
        }

        public class NoteData
        {
            public string Id { get; set; }
            public string NotebookId { get; set; }
            public string Title { get; set; }
            public string Body { get; set; }
            public bool BodyIsHtml { get; set; }
            public List<string> Tags { get; set; } = new();
            public bool IsPinned { get; set; }
            public DateTime CreatedOnUtc { get; set; }
            public DateTime UpdatedOnUtc { get; set; }
            public DateTime LastViewedOnUtc { get; set; }
            public List<ImageData> Images { get; set; } = new();
            public List<RecordingData> Recordings { get; set; } = new();
            public List<FileData> Files { get; set; } = new();
        }

        public class ImageData
        {
            /// <summary>The path in the ZIP file</summary>
            public string File { get; set; }
            public string Title { get; set; }
            public string Description { get; set; }
        }

        public class FileData
        {
            /// <summary>The path in the ZIP file</summary>
            public string File { get; set; }
            public string Name { get; set; }
            public DateTime CreatedOnUtc { get; set; }
        }

        public class RecordingData
        {
            /// <summary>The path in the ZIP file</summary>
            public string File { get; set; }
            public string Title { get; set; }
            public int DurationSeconds { get; set; }
            public DateTime CreatedOnUtc { get; set; }
        }
    }
}
