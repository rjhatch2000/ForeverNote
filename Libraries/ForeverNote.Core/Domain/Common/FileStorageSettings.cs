using ForeverNote.Core.Configuration;
using System.Collections.Generic;

namespace ForeverNote.Core.Domain.Common
{
    /// <summary>
    /// Where the images, recordings and files of the notes are. See ContentStore.
    /// </summary>
    public class FileStorageSettings : ISettings
    {
        /// <summary>
        /// Gets or sets a value indicating whether new ones go to the database instead of the folder
        /// </summary>
        public bool InDatabase { get; set; }

        /// <summary>
        /// Gets or sets the folder, or null for the one in App_Data
        /// </summary>
        public string Folder { get; set; }

        /// <summary>
        /// Gets or sets the earlier folders, which can have files until those are moved. An empty one is the one in App_Data.
        /// </summary>
        public List<string> OldFolders { get; set; } = new();
    }
}
