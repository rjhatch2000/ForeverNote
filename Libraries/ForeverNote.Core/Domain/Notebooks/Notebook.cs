using ForeverNote.Core.Domain.Catalog;
using ForeverNote.Core.Domain.Localization;
using System.Collections.Generic;

namespace ForeverNote.Core.Domain.Notebooks
{
    /// <summary>
    /// Represents a notebook
    /// </summary>
    public partial class Notebook : BaseEntity, IUserOwned, ILocalizedEntity, ITreeNode
    {
        public string UserId { get; set; }

        public Notebook()
        {
            Locales = new List<LocalizedProperty>();
        }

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
        public bool Pinned { get; set; } //TODO: Renamed from ShowOnHomePage

        /// <summary>
        /// Gets or sets a value indicating whether to expand the children notebooks in the navigation
        /// </summary>
        public bool NavigationExpanded { get; set; } = false;

        /// <summary>
        /// Gets or sets a value indicating whether this is where notes without a notebook go. At most one is.
        /// </summary>
        public bool IsInbox { get; set; }

        /// <summary>The order of a notebook that didn't get another one</summary>
        public const int DEFAULT_DISPLAY_ORDER = 999;

        /// <summary>Puts the Inbox at the top</summary>
        public const int INBOX_DISPLAY_ORDER = -999;

        /// <summary>
        /// Gets or sets the display order, between the notebooks with the same parent. The lowest one comes first, and the same ones go by name.
        /// </summary>
        public int DisplayOrder { get; set; } = DEFAULT_DISPLAY_ORDER;

        /// <summary>
        /// Gets or sets the Icon
        /// </summary>
        public string Icon { get; set; }

        /// <summary>
        /// Gets or sets the Default sort
        /// </summary>
        public int DefaultSort { get; set; } = -1;

        /// <summary>
        /// Gets or sets the collection of locales
        /// </summary>
        public IList<LocalizedProperty> Locales { get; set; }
    }
}
