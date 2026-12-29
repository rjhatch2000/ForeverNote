namespace ForeverNote.Core.Models.Notebooks
{
    //TODO: Should this, in fact, inherit from BaseEntity, or should it have it's own hierarchy structure from somewhere else?
    public class NotebookUpdateModel : BaseEntity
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

        /// <summary>
        /// Gets or sets the picture identifier
        /// </summary>
        public string PictureId { get; set; }

        /// <summary>
        /// Gets or sets the page size
        /// </summary>
        public int PageSize { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether to show the notebook on home page
        /// </summary>
        public bool Pinned { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether to expand the children notebooks in the navigation
        /// </summary>
        public bool NavigationExpanded { get; set; } = false;

        /////// <summary>
        /////// Gets or sets a value indicating whether to show featured notes on home page
        /////// </summary>
        ////public bool FeaturedNotesOnHomePage { get; set; }

        /////// <summary>
        /////// Gets or sets a value indicating whether to show the notebook on search box
        /////// </summary>
        ////public bool ShowOnSearchBox { get; set; }

        /////// <summary>
        /////// Gets or sets the display order on search box notebook
        /////// </summary>
        ////public int SearchBoxDisplayOrder { get; set; }

        /// <summary>
        /// Gets or sets the display order
        /// </summary>
        public int? DisplayOrder { get; set; }

        /////// <summary>
        /////// Gets or sets the flag
        /////// </summary>
        ////public string Flag { get; set; }

        /////// <summary>
        /////// Gets or sets the flag style
        /////// </summary>
        ////public string FlagStyle { get; set; }

        /// <summary>
        /// Gets or sets the Icon
        /// </summary>
        public string Icon { get; set; }

        /// <summary>
        /// Gets or sets the Default sort
        /// </summary>
        public int DefaultSort { get; set; } = -1;

        /////// <summary>
        /////// Gets or sets the hide on catalog page (subnotebook)
        /////// </summary>
        ////public bool HideOnCatalog { get; set; }
    }
}
