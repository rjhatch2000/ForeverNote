using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ForeverNote.Web.Common.UI
{
    /// <summary>
    /// Represents a HTML helper; inspired by nop's INopHtmlHelper
    /// </summary>
    public partial interface IForeverNoteHtmlHelper
    {
        /// <summary>
        /// Specify system name of menu item that should be selected (expanded)
        /// </summary>
        /// <param name="systemName">System name</param>
        void SetActiveMenuItemSystemName(string systemName);

        /// <summary>
        /// Get system name of menu item that should be selected (expanded)
        /// </summary>
        /// <returns>System name</returns>
        string? GetActiveMenuItemSystemName();
    }
}
