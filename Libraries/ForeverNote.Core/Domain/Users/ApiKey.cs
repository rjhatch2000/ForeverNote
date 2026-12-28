using System;

namespace ForeverNote.Core.Domain.Users
{
    /// <summary>
    /// A key that another program signs in with, instead of a password. Without the row the key doesn't work anymore.
    /// </summary>
    public class ApiKey : BaseEntity
    {
        /// <summary>
        /// Gets or sets the name that the user gave it, to know which program has it
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// Gets or sets the SHA-256 hash of the key. The key itself isn't stored anywhere.
        /// </summary>
        public string KeyHash { get; set; }

        /// <summary>
        /// Gets or sets the user that the program works for
        /// </summary>
        public string UserId { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the program can do everything. If not, it can only add notes
        /// and tasks, and see the notebooks and projects to add them to.
        /// </summary>
        public bool HasFullAccess { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the program can also see the alerts that go off, with the titles of
        /// their notes, and dismiss them. One with full access always can.
        /// </summary>
        public bool CanSeeAlerts { get; set; }

        /// <summary>
        /// Gets or sets when the key was last used, to the minute, or null
        /// </summary>
        public DateTime? LastUsedOnUtc { get; set; }
    }
}
