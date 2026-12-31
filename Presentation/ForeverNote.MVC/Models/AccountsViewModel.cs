using ForeverNote.Core.Domain.Users;

namespace ForeverNote.MVC.Models
{
    public class AccountsViewModel
    {
        public IList<User> Users { get; set; } = [];

        /// <summary>Who registered, and has to be approved</summary>
        public IList<User> Waiting { get; set; } = [];

        public RegistrationSettings Registration { get; set; } = new();

        public InactivitySettings Inactivity { get; set; } = new();

        /// <summary>Without the one that everyone has</summary>
        public IList<Role> Roles { get; set; } = [];

        /// <summary>The ids of the accounts that this user can change</summary>
        public IReadOnlySet<string> CanManage { get; set; } = new HashSet<string>();

        /// <summary>The ids of the roles that this user can give and take</summary>
        public IReadOnlySet<string> CanGive { get; set; } = new HashSet<string>();

        /// <summary>Whether links for a new password can be emailed</summary>
        public bool CanEmailLinks { get; set; }
    }
}
