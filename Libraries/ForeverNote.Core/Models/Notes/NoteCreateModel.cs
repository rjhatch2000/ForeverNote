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
        /// Gets or sets the notebook identifier
        /// </summary>
        public string NotebookId { get; set; }
    }
}
