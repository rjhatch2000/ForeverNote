using System.Collections.Generic;

namespace ForeverNote.Core.Models.Notes
{
    public class NoteCreateModel
    {
        /// <summary>
        /// Gets or sets the name
        /// </summary>
        public string Title { get; set; }

        /// <summary>
        /// Gets or sets the description
        /// </summary>
        public string Body { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the body is HTML. If not, it is plain text.
        /// </summary>
        public bool BodyIsHtml { get; set; }

        /// <summary>
        /// Gets or sets the notebook identifier
        /// </summary>
        public string NotebookId { get; set; }

        /// <summary>
        /// Gets or sets the tags, or null
        /// </summary>
        public IList<string> Tags { get; set; }

        /// <summary>
        /// Gets or sets the images, or null
        /// </summary>
        public IList<NoteCreateImageModel> Images { get; set; }
    }

    public class NoteCreateImageModel
    {
        public string Title { get; set; }

        /// <summary>
        /// Gets or sets the file (JPEG, PNG, GIF or WebP), as base64 in JSON
        /// </summary>
        public byte[] Content { get; set; }
    }
}
