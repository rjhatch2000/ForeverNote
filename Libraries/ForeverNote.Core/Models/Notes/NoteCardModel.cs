namespace ForeverNote.Core.Models.Notes
{
    //TODO: Should this, in fact, inherit from BaseEntity, or should it have it's own hierarchy structure from somewhere else?
    public class NoteCardModel : BaseEntity
    {
        /// <summary>
        /// Gets or sets the Title
        /// </summary>
        public string Title { get; set; }

        /// <summary>
        /// Gets or sets the description
        /// </summary>
        public string ShortBody { get; set; }

        /// <summary>
        /// Gets or sets the parent notebook identifier
        /// </summary>
        public string NotebookId { get; set; }

        /// <summary>
        /// Gets or sets the display order
        /// </summary>
        public int DisplayOrder { get; set; }

        /////// <summary>
        /////// Gets or sets the Icon
        /////// </summary>
        ////public string Icon { get; set; }
    }
}
