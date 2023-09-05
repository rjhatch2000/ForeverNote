namespace ForeverNote.Core.Models.Notebooks
{
    public class NotebookCreateModel
    {
        /// <summary>
        /// Gets or sets the name
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// Gets or sets the description
        /// </summary>
        public string Description { get; set; }

        /// <summary>
        /// Gets or sets the parent notebook identifier
        /// </summary>
        public string ParentNotebookId { get; set; }
    }
}
