using ForeverNote.Core.Configuration;
using System;

namespace ForeverNote.Core.Domain.Users
{
    /// <summary>
    /// When an account that nobody uses counts as inactive, and when it is deleted
    /// </summary>
    public class InactivitySettings : ISettings
    {
        public const int MAX_MONTHS = 120;

        public bool IsEnabled { get; set; } = true;

        /// <summary>
        /// Gets or sets after how many months without any use the emails about it start
        /// </summary>
        public int InactiveMonths { get; set; } = 3;

        /// <summary>
        /// Gets or sets after how many months without any use the account is deleted
        /// </summary>
        public int DeleteMonths { get; set; } = 7;

        /// <summary>
        /// Not for administrators. Also not for an account that is switched off: its user can't sign in to keep it.
        /// </summary>
        public bool IsInactive(User user)
        {
            return IsEnabled && user is { Active: true, Deleted: false, IsSystemAccount: false, IsAdministrator: false }
                && user.LastActivityDateUtc <= DateTime.UtcNow.AddMonths(-InactiveMonths);
        }
    }
}
