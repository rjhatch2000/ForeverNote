using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Users;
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
        private User _user;

        public CurrentAccount(ICurrentUser currentUser, IUserService userService)
        {
            _currentUser = currentUser;
            _userService = userService;
        }

        /// <returns>Null when nobody is signed in</returns>
        public async Task<User> Get() => _user ??= await _userService.GetUserById(_currentUser.Id);

        /// <summary>
        /// Whether it can change the settings, backups and accounts. From the database, so taking it away works at once.
        /// </summary>
        public async Task<bool> IsAdmin() => await Get() is { IsAdmin: true, Active: true, Deleted: false };
    }
}
