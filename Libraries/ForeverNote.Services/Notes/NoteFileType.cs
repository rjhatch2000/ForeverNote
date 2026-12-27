using System;
using System.Collections.Generic;
using System.IO;

namespace ForeverNote.Services.Notes
{
    public enum NoteFileKind
    {
        Other,
        /// <summary>The browser can show it in a tab of its own</summary>
        Document,
        Sound,
        Video,
    }

    /// <summary>
    /// What a browser can do with a file, by its extension
    /// </summary>
    public static class NoteFileType
    {
        public const string DOWNLOAD = "application/octet-stream";

        // Never add HTML, SVG or XML: those can have scripts, which would run as a part of the app
        private static readonly Dictionary<string, (NoteFileKind Kind, string MimeType)> _types = new(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = (NoteFileKind.Document, "application/pdf"),
            [".txt"] = (NoteFileKind.Document, "text/plain; charset=utf-8"),
            [".md"] = (NoteFileKind.Document, "text/plain; charset=utf-8"),
            [".csv"] = (NoteFileKind.Document, "text/plain; charset=utf-8"),
            [".log"] = (NoteFileKind.Document, "text/plain; charset=utf-8"),
            [".jpg"] = (NoteFileKind.Document, "image/jpeg"),
            [".jpeg"] = (NoteFileKind.Document, "image/jpeg"),
            [".png"] = (NoteFileKind.Document, "image/png"),
            [".gif"] = (NoteFileKind.Document, "image/gif"),
            [".webp"] = (NoteFileKind.Document, "image/webp"),
            [".mp3"] = (NoteFileKind.Sound, "audio/mpeg"),
            [".m4a"] = (NoteFileKind.Sound, "audio/mp4"),
            [".aac"] = (NoteFileKind.Sound, "audio/aac"),
            [".wav"] = (NoteFileKind.Sound, "audio/wav"),
            [".flac"] = (NoteFileKind.Sound, "audio/flac"),
            [".ogg"] = (NoteFileKind.Sound, "audio/ogg"),
            [".oga"] = (NoteFileKind.Sound, "audio/ogg"),
            [".opus"] = (NoteFileKind.Sound, "audio/ogg"),
            [".mp4"] = (NoteFileKind.Video, "video/mp4"),
            [".m4v"] = (NoteFileKind.Video, "video/mp4"),
            // Browsers don't know video/quicktime, but they can play most of these
            [".mov"] = (NoteFileKind.Video, "video/mp4"),
            [".webm"] = (NoteFileKind.Video, "video/webm"),
            [".ogv"] = (NoteFileKind.Video, "video/ogg"),
        };

        public static NoteFileKind GetKind(string name) => _types.GetValueOrDefault(Path.GetExtension(name ?? "")).Kind;

        /// <returns>DOWNLOAD when the browser shouldn't open it</returns>
        public static string GetMimeType(string name) => _types.GetValueOrDefault(Path.GetExtension(name ?? "")).MimeType ?? DOWNLOAD;
    }
}
