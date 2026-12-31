using ForeverNote.Core.Data.Postgres;
using ForeverNote.Core.Domain.Media;
using ForeverNote.Core.Domain.Messages;
using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Domain.Reports;
using ForeverNote.Core.Domain.Users;
using ForeverNote.Services.Tasks;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ForeverNote.Services.Users
{
    /// <summary>
    /// Deletes an account with everything that is of it. Only the access log and the counts of earlier days stay, and the
    /// backups from before it.
    /// </summary>
    public class AccountDeletion
    {
        // The database refuses to change the log. The counts are only numbers, and without them the totals of the past would change.
        private static readonly Type[] _kept = [typeof(AccessLogEntry), typeof(UsageCount), typeof(Invitation)];

        private readonly ForeverNoteDbContext _context;
        private readonly ContentStore _contentStore;
        private readonly AccessLog _accessLog;

        public AccountDeletion(ForeverNoteDbContext context, ContentStore contentStore, AccessLog accessLog)
        {
            _context = context;
            _contentStore = contentStore;
            _accessLog = accessLog;
        }

        /// <summary>
        /// Without an administrator nobody could manage the app anymore
        /// </summary>
        public async Task<bool> IsOnlyAdministrator(User user)
        {
            return user.IsAdministrator && !await _context.Set<User>()
                .AnyAsync(x => x.Id != user.Id && x.Active && !x.Deleted && !x.IsSystemAccount && x.RoleIds.Contains(Role.ADMINISTRATOR_ID));
        }

        /// <summary>
        /// Deletes the account of who is signed in. Check the password first.
        /// </summary>
        /// <returns>What is wrong, or null when it is deleted</returns>
        public Task<string> DeleteOwn(User user)
        {
            return Delete(user.Id, async x => await IsOnlyAdministrator(x) ? "You are the only administrator. Give someone else that role first." : null,
                _ => _accessLog.Add("Deleted their own account"));
        }

        /// <summary>
        /// Deletes the account of someone else, which has to be switched off already
        /// </summary>
        /// <returns>What is wrong, or null when it is deleted</returns>
        public Task<string> DeleteOther(User user)
        {
            return Delete(user.Id, x => Task.FromResult(x.Active ? "Switch the account off first." : null), x => _accessLog.Add("Deleted the account", x));
        }

        /// <summary>
        /// Deletes an account that isn't used anymore, see <see cref="InactiveAccounts"/>. Not when anything about that changed
        /// since the user was loaded.
        /// </summary>
        /// <returns>What is wrong, or null when it is deleted</returns>
        public Task<string> DeleteInactive(User user)
        {
            return Delete(user.Id,
                x => Task.FromResult(x is { Active: true, IsAdministrator: false } && x.LastActivityDateUtc == user.LastActivityDateUtc && x.InactivityDeleteOnUtc == user.InactivityDeleteOnUtc
                    ? null : "It changed in the meantime."),
                x => _accessLog.Add("Deleted the inactive account", x, $"Last used on {x.LastActivityDateUtc:yyyy-MM-dd}"));
        }

        /// <param name="getError">Why this account can't be deleted, or null. Nobody can change the account after it.</param>
        private async Task<string> Delete(string id, Func<User, Task<string>> getError, Func<User, Task> addToLog)
        {
            List<string> fileIds;
            await using (var transaction = await _context.Database.BeginTransactionAsync())
            {
                // So two administrators can't both rely on the other one
                _ = await _context.Database.ExecuteSqlRawAsync("lock table users in share row exclusive mode");
                var user = await _context.Set<User>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && !x.IsSystemAccount);
                if (user == null)
                    return "This account doesn't exist anymore.";
                if (await getError(user) is { } error)
                    return error;

                // First, because it looks up who does it
                await addToLog(user);

                fileIds = await _context.Set<NoteFile>().IgnoreQueryFilters().Where(x => x.UserId == id).Select(x => x.Id)
                    .Concat(_context.Set<NoteRecording>().IgnoreQueryFilters().Where(x => x.UserId == id).Select(x => x.Id))
                    .Concat(_context.Set<Picture>().IgnoreQueryFilters().Where(x => x.UserId == id).Select(x => x.Id))
                    .ToListAsync();

                // Everything that says whose it is, so also a table that is added later
                foreach (var type in _context.Model.GetEntityTypes().Where(x => !_kept.Contains(x.ClrType) && x.FindProperty("UserId") != null))
                {
                    var sql = $"delete from {type.GetTableName()} where user_id = {{0}}";
                    _ = await _context.Database.ExecuteSqlRawAsync(sql, id);
                }
                // Both the ones that they sent, and the one that they came with
                _ = await _context.Set<Invitation>().Where(x => x.InvitedByUserId == id || x.UserId == id || x.Email == user.Email).ExecuteDeleteAsync();
                // Also those from before there was an account
                _ = await _context.Set<QueuedEmail>().Where(x => x.To == user.Email).ExecuteDeleteAsync();
                // Otherwise they count for the rest of the day
                var today = DateOnly.FromDateTime(DateTime.UtcNow);
                _ = await _context.Set<UsageCount>().Where(x => x.UserId == id && x.Day >= today).ExecuteDeleteAsync();
                _ = await _context.Set<User>().Where(x => x.Id == id).ExecuteDeleteAsync();
                await transaction.CommitAsync();
            }
            // They stay in the folder Deleted for as long as a backup has their rows
            _contentStore.Delete(fileIds);
            return null;
        }
    }
}
