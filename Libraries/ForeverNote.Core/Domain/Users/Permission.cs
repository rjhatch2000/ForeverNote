namespace ForeverNote.Core.Domain.Users
{
    /// <summary>
    /// What a <see cref="Role"/> can allow. Reading what someone else wrote isn't one of them, on purpose: see ForeverNoteDbContext.
    /// The names are in the database, so they have to stay the same.
    /// </summary>
    public enum Permission
    {
        /// <summary>Make invitations</summary>
        InviteOthers,
        /// <summary>See who has an account</summary>
        ViewAccounts,
        /// <summary>Approve, unlock and switch off accounts, and email links for a new password</summary>
        ManageAccounts,
        /// <summary>Make roles, and give them to others</summary>
        ManageRoles,
        /// <summary>See what was done with <see cref="AccessLogEntry"/></summary>
        ViewAccessLog,
        /// <summary>The settings of the app, the storage, the email account and who can register</summary>
        ManageSettings,
        /// <summary>The scheduled tasks and the folder of the backups</summary>
        ManageScheduledTasks,
        /// <summary>How much there is of all accounts together, and how it grows</summary>
        ViewReports,
        /// <summary>The same for each account</summary>
        ViewAccountUsage,
    }
}
