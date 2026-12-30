using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Users;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ForeverNote.Services.Users
{
    /// <summary>
    /// The account of who is signed in
    /// </summary>
    public class CurrentAccount
    {
        private readonly ICurrentUser _currentUser;
        private readonly IUserService _userService;
        private readonly RoleService _roleService;
        private User _user;
        private IReadOnlySet<Permission> _permissions;

        public CurrentAccount(ICurrentUser currentUser, IUserService userService, RoleService roleService)
        {
            _currentUser = currentUser;
            _userService = userService;
            _roleService = roleService;
        }

        /// <returns>Null when nobody is signed in</returns>
        public async Task<User> Get() => _user ??= await _userService.GetUserById(_currentUser.Id);

        /// <summary>
        /// What its roles allow. From the database at every request, so taking it away works at once.
        /// </summary>
        public async Task<bool> Can(Permission permission) => (_permissions ??= _roleService.GetPermissions(await Get())).Contains(permission);
    }
}
