using System;

namespace ForeverNote.Core.Domain.Users
{
    /// <summary>
    /// A link to make an account with. Someone with an account sent it, or the person asked for it on the Register page.
    /// </summary>
    public class Invitation : BaseEntity
    {
        /// <summary>
        /// Gets or sets the SHA-256 hash of the code in the link. The code itself isn't stored anywhere.
        /// </summary>
        public string CodeHash { get; set; }

        /// <summary>
        /// Gets or sets the email address that the account gets
        /// </summary>
        public string Email { get; set; }

        /// <summary>
        /// Gets or sets who sent the invitation, or null when the person asked for the link
        /// </summary>
        public string InvitedByUserId { get; set; }

        /// <summary>
        /// Gets or sets until when the link works
        /// </summary>
        public DateTime ExpiresOnUtc { get; set; }

        /// <summary>
        /// Gets or sets when the account was made, or null
        /// </summary>
        public DateTime? UsedOnUtc { get; set; }

        /// <summary>
        /// Gets or sets the account that was made, or null
        /// </summary>
        public string UserId { get; set; }
    }
}
