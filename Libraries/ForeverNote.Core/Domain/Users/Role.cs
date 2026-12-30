using System;
using System.Collections.Generic;
using System.Linq;

namespace ForeverNote.Core.Domain.Users
{
    /// <summary>
    /// What a group of users can do besides using their own notes. A user can have several: their permissions add up.
    /// </summary>
    public class Role : BaseEntity
    {
        /// <summary>Can do everything, also what is added later. It can't be changed or deleted.</summary>
        public const string ADMINISTRATOR_ID = "administrator";

        /// <summary>Everyone has this one, without it being in <see cref="User.RoleIds"/>. It can't be deleted.</summary>
        public const string USER_ID = "user";

        public const int MAX_NAME_LENGTH = 40;

        public string Name { get; set; }

        /// <summary>The names of the <see cref="Permission"/>s</summary>
        public List<string> PermissionNames { get; set; } = [];

        /// <summary>As the value of a limit: this role takes the limits of the others away</summary>
        public const int NO_LIMIT = -1;

        // Null when the role says nothing about it. With several roles the highest one counts, and without any there is no limit.
        public int? MaxNotebooks { get; set; }
        public int? MaxNotes { get; set; }
        public int? MaxProjects { get; set; }
        public int? MaxTasks { get; set; }
        public int? MaxMegabytes { get; set; }

        public int? GetLimit(Limit limit) => limit switch
        {
            Limit.Notebooks => MaxNotebooks,
            Limit.Notes => MaxNotes,
            Limit.Projects => MaxProjects,
            Limit.Tasks => MaxTasks,
            _ => MaxMegabytes,
        };

        public void SetLimit(Limit limit, int? value)
        {
            switch (limit)
            {
                case Limit.Notebooks: MaxNotebooks = value; break;
                case Limit.Notes: MaxNotes = value; break;
                case Limit.Projects: MaxProjects = value; break;
                case Limit.Tasks: MaxTasks = value; break;
                default: MaxMegabytes = value; break;
            }
        }

        public bool HasLimits => Enum.GetValues<Limit>().Any(x => GetLimit(x) != null);

        public bool IsAdministrator => Id == ADMINISTRATOR_ID;

        public bool IsEveryone => Id == USER_ID;

        public IReadOnlySet<Permission> GetPermissions()
        {
            if (IsAdministrator)
                return Enum.GetValues<Permission>().ToHashSet();

            // A newer version of the app can have others
            var permissions = PermissionNames.Where(x => Enum.IsDefined(typeof(Permission), x)).Select(Enum.Parse<Permission>).ToHashSet();
            // Nobody can do these without seeing the accounts
            if (permissions.Contains(Permission.ManageAccounts) || permissions.Contains(Permission.ManageRoles))
                _ = permissions.Add(Permission.ViewAccounts);
            // It is on the page with the reports
            if (permissions.Contains(Permission.ViewAccountUsage))
                _ = permissions.Add(Permission.ViewReports);
            return permissions;
        }
    }
}
