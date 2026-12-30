using ForeverNote.Core.Configuration;

namespace ForeverNote.Core.Domain.Users
{
    public enum RegistrationMode
    {
        /// <summary>Only with an invitation, or when the administrator adds the account</summary>
        Closed = 0,
        /// <summary>The administrator decides about each account</summary>
        Approval = 1,
        Open = 2,
    }

    /// <summary>
    /// Who can make an account, and who can invite others
    /// </summary>
    public class RegistrationSettings : ISettings
    {
        public RegistrationMode Mode { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether every user can invite others. If not, only the administrator and the
        /// users with <see cref="User.CanInvite"/>.
        /// </summary>
        public bool EveryoneCanInvite { get; set; }

        /// <summary>
        /// Gets or sets the address of the app, for the links in emails. It can't come from the request: a visitor chooses
        /// what that says, and could send others a link to another website.
        /// </summary>
        public string Address { get; set; }
    }
}
