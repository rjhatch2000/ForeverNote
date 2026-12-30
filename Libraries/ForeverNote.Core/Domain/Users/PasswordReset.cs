using System;

namespace ForeverNote.Core.Domain.Users
{
    /// <summary>
    /// A code that was asked for on the login page, to choose a new password without the old one
    /// </summary>
    public class PasswordReset : BaseEntity
    {
        /// <summary>
        /// Gets or sets the SHA-256 hash of the code. The code itself is only in a file or an email.
        /// </summary>
        public string CodeHash { get; set; }

        /// <summary>
        /// Gets or sets until when the code works
        /// </summary>
        public DateTime ExpiresOnUtc { get; set; }

        /// <summary>
        /// Gets or sets when a new password was chosen with the code, or null
        /// </summary>
        public DateTime? UsedOnUtc { get; set; }

        /// <summary>
        /// Gets or sets the user that got the new password. An emailed link has it from the start, because it is only for that user.
        /// </summary>
        public string UserId { get; set; }
    }
}
