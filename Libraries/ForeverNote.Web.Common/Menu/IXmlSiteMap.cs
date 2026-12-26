using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ForeverNote.Web.Common.Menu
{
    public partial interface IXmlSiteMap
    {
        /// <summary>
        /// Root node
        /// </summary>
        SiteMapNode RootNode { get; set; }

        /// <summary>
        /// Load sitemap
        /// </summary>
        /// <param name="physicalPath">Filepath to load a sitemap</param>
        /// <returns>A task that represents the asynchronous operation</returns>
        Task LoadFromAsync(string physicalPath);

        Task PopulateNavigationAsync();
    }
}
