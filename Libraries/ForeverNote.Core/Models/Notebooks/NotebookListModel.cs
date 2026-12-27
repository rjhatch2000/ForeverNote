using System.Collections.Generic;

namespace ForeverNote.Core.Models.Notebooks
{
    //TODO: Should this, in fact, inherit from BaseEntity, or should it have it's own hierarchy structure from somewhere else?
    public class NotebookListModel : BaseEntity
    {
        //TODO: Should this be a "Notebook" and "Children"? or just a few minimal properties?

        /// <summary>
        /// Gets or sets the name
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// Gets or sets the description
        /// </summary>
        public string Description { get; set; }

        /////// <summary>
        /////// Gets or sets the parent notebook identifier
        /////// </summary>
        ////public string ParentNotebookId { get; set; }

        /// <summary>
        /// Gets or sets the display order
        /// </summary>
        public int DisplayOrder { get; set; }

        public bool Pinned { get; set; }
        public bool NavigationExpanded {  get; set; }
        public bool IsInbox { get; set; }

        /// <summary>
        /// Gets or sets the address of the picture, or null
        /// </summary>
        public string PictureUrl { get; set; }

        /// <summary>
        /// Gets or sets the Icon
        /// </summary>
        public string Icon { get; set; }

        /// <summary>
        /// A list of Child notebooks
        /// </summary>
        public IList<NotebookListModel> Children { get; set; }

        /// <summary>
        /// Gets the count of how many notes exist in the notebook
        /// </summary>
        public int NoteCount { get; set; }
    }
}
