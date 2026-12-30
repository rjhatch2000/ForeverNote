using ForeverNote.Core.Data;
using ForeverNote.Core.Data.Postgres;
using ForeverNote.Core.Domain.Users;
using System.Threading.Tasks;

namespace ForeverNote.Services.Users
{
    /// <summary>
    /// What the current user has, and can have. ForeverNoteDbContext checks every change; this is to show it, and to refuse something early.
    /// </summary>
    public class UsageLimits
    {
        private readonly ForeverNoteDbContext _context;
        private readonly ICurrentUser _currentUser;

        public UsageLimits(ForeverNoteDbContext context, ICurrentUser currentUser)
        {
            _context = context;
            _currentUser = currentUser;
        }

        /// <returns>Only for who is signed in</returns>
        public async Task<(AccountLimits Limits, UserUsage Usage)> Get()
        {
            return (await AccountLimits.Read(_context, _currentUser.Id), await UserUsage.Read(_context, _currentUser.Id));
        }

        // Null when there is nothing to check
        private async Task<(AccountLimits Limits, UserUsage Usage)?> GetToCheck()
        {
            // What the app does by itself has no limits
            if (!_currentUser.IsRestricted || _currentUser.Id == null)
                return null;
            var limits = await AccountLimits.Read(_context, _currentUser.Id);
            return limits.IsEmpty ? null : (limits, await UserUsage.Read(_context, _currentUser.Id));
        }

        /// <returns>What to tell someone who uses more than their megabytes, or null</returns>
        public async Task<string> GetSizeWarning()
        {
            return await GetToCheck() is { } check && check.Limits.IsOver(Limit.Megabytes, check.Usage) ? check.Limits.GetError(Limit.Megabytes).Message : null;
        }

        /// <exception cref="LimitException"></exception>
        public async Task CheckSize()
        {
            if (await GetSizeWarning() is { } message)
                throw new LimitException(message);
        }

        /// <exception cref="LimitException"></exception>
        public async Task CheckNewNote()
        {
            if (await GetToCheck() is not { } check)
                return;
            if (check.Limits.IsOver(Limit.Megabytes, check.Usage))
                throw check.Limits.GetError(Limit.Megabytes);
            if (check.Limits.IsFull(Limit.Notes, check.Usage))
                throw check.Limits.GetError(Limit.Notes);
        }
    }
}
