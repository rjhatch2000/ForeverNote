using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ForeverNote.Core.Data.Postgres
{
    /// <summary>
    /// Looks up whose something is, by its id
    /// </summary>
    public class OwnedIds
    {
        private static readonly Regex _id = new(@"^[0-9a-fA-F]{24}\z");

        private readonly ForeverNoteDbContext _context;
        private readonly ICurrentUser _currentUser;

        public OwnedIds(ForeverNoteDbContext context, ICurrentUser currentUser)
        {
            _context = context;
            _currentUser = currentUser;
        }

        public static bool IsId(string text) => text != null && _id.IsMatch(text);

        /// <returns>The owners of the ids that exist, by id</returns>
        private async Task<Dictionary<string, string>> GetOwners(IEnumerable<string> ids, CancellationToken cancellationToken)
        {
            var owners = new Dictionary<string, string>();
            foreach (var chunk in ids.Where(IsId).Distinct().Chunk(10_000))
            {
                foreach (var row in await _context.GetOwners(chunk).ToListAsync(cancellationToken))
                    owners[row.Id] = row.UserId;
            }
            return owners;
        }

        /// <summary>
        /// Whether one of these is something of another user. What isn't an id is ignored.
        /// </summary>
        public async Task<bool> HasOfOthers(IReadOnlyCollection<string> ids, CancellationToken cancellationToken = default)
        {
            return ids.Any(IsId) && (await GetOwners(ids, cancellationToken)).Values.Any(x => x != _currentUser.Id);
        }

        /// <summary>
        /// For an import, which keeps the ids of the file: other ids for the ones that another user has already. They are always
        /// the same for the same user, so a second import knows what is here already.
        /// </summary>
        /// <returns>The new ids, by the ids in the file. Without the ones that can stay.</returns>
        public async Task<Dictionary<string, string>> GetReplacements(IEnumerable<string> ids, CancellationToken cancellationToken = default)
        {
            var own = ids.Where(IsId).Distinct().ToDictionary(x => x, GetOwnId);
            var owners = await GetOwners(own.Keys.Concat(own.Values), cancellationToken);
            return own
                .Where(x => owners.GetValueOrDefault(x.Key) is var owner && owner != _currentUser.Id
                    // Also when the other user has deleted it since
                    && (owner != null || owners.ContainsKey(x.Value)))
                .ToDictionary(x => x.Key, x => x.Value);
        }

        private string GetOwnId(string id) => Convert.ToHexStringLower(SHA256.HashData(Encoding.ASCII.GetBytes($"{_currentUser.Id} {id}")))[..24];
    }

    /// <summary>The owner of something, see <see cref="OwnedIds"/></summary>
    public class OwnedId
    {
        public string Id { get; set; }
        public string UserId { get; set; }
    }
}
