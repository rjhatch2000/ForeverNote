using ForeverNote.Core.Domain.Users;

namespace ForeverNote.MVC.Models
{
    /// <param name="Counts">How many accounts have each role, by its id</param>
    /// <param name="CanChange">The ids of the roles that this user can change</param>
    public record RolesViewModel(IList<Role> Roles, IReadOnlyDictionary<string, int> Counts, IReadOnlySet<string> CanChange);

    /// <param name="Id">Null for a new one</param>
    /// <param name="Allowed">What this user can do, and so can allow others</param>
    public record RoleViewModel(string? Id, string Name, IReadOnlySet<Permission> Permissions, IReadOnlySet<Permission> Allowed, string? Error = null);

    /// <param name="Page">From 1</param>
    public record AccessLogViewModel(IList<AccessLogEntry> Entries, int Page, bool HasMore);

    public static class PermissionTexts
    {
        /// <summary>In the order of the pages</summary>
        public static IReadOnlyList<(Permission Permission, string Name, string Text)> All { get; } =
        [
            (Permission.InviteOthers, "Invite others", "Send someone a link to make an account."),
            (Permission.ViewAccounts, "See accounts", "Who has an account, their roles, and when they signed in last."),
            (Permission.ManageAccounts, "Manage accounts", "Approve, unlock and switch off accounts, and email a link for a new password. Also sees the accounts and all invitations."),
            (Permission.ManageRoles, "Manage roles", "Make roles and give them to others, but only with what they can do themselves. Also sees the accounts."),
            (Permission.ViewReports, "See reports", "How many notes, projects and so on there are together, and how that grows. Not with fewer than 5 accounts."),
            (Permission.ViewAccountUsage, "See counts per account", "The same numbers for each account, with the email address. Also sees the reports."),
            (Permission.ViewAccessLog, "See the access log", "Who did what on these pages."),
            (Permission.ManageSettings, "Change the settings", "Of the app, storage, email and registering. Only for people you trust with everything: whoever controls the email account can also read the links for new passwords."),
            (Permission.ManageScheduledTasks, "Manage scheduled tasks", "Also where backups are copied to. Only for people you trust with everything: a backup has the notes of everyone."),
        ];

        public static string GetName(Permission permission) => All.First(x => x.Permission == permission).Name;
    }
}
