using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Users;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ForeverNote.Services.Users
{
    /// <summary>
    /// Remembers what users do with their permissions. It has no way to change or delete something.
    /// </summary>
    public class AccessLog
    {
        public const int PAGE_SIZE = 50;

        private readonly IRepository<AccessLogEntry> _repository;
        private readonly CurrentAccount _currentAccount;

        public AccessLog(IRepository<AccessLogEntry> repository, CurrentAccount currentAccount)
        {
            _repository = repository;
            _currentAccount = currentAccount;
        }

        /// <param name="action">Like "Switched off the account"</param>
        public Task Add(string action, User about, string details = null) => Add(action, about.Email, details, about.Id);

        public async Task Add(string action, string about = null, string details = null, string aboutUserId = null)
        {
            var user = await _currentAccount.Get();
            _ = await _repository.InsertAsync(new AccessLogEntry { UserId = user?.Id, UserEmail = user?.Email, Action = action, About = about, AboutUserId = aboutUserId, Details = details });
        }

        /// <param name="page">From 1, with the last ones first</param>
        public (IList<AccessLogEntry> Entries, bool HasMore) GetPage(int page)
        {
            var entries = _repository.Table.OrderByDescending(x => x.CreatedOnUtc).ThenBy(x => x.Id).Skip((page - 1) * PAGE_SIZE).Take(PAGE_SIZE + 1).ToList();
            return (entries.Take(PAGE_SIZE).ToList(), entries.Count > PAGE_SIZE);
        }
    }
}
