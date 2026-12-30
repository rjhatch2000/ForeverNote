using ForeverNote.Core.Domain;
using ForeverNote.Core.Domain.Media;
using ForeverNote.Core.Domain.Notebooks;
using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Domain.Projects;
using ForeverNote.Core.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ForeverNote.Core.Data.Postgres
{
    /// <summary>
    /// How much a user has, without what is in the trash. The same things count as in the reports.
    /// </summary>
    public record UserUsage(int Notebooks, int Notes, int Projects, int Tasks, long Bytes)
    {
        public const long MEGABYTE = 1024 * 1024;

        /// <summary>In what the limit is in, but bytes instead of megabytes</summary>
        public long Get(Limit limit) => limit switch
        {
            Limit.Notebooks => Notebooks,
            Limit.Notes => Notes,
            Limit.Projects => Projects,
            Limit.Tasks => Tasks,
            _ => Bytes,
        };

        public static async Task<UserUsage> Read(ForeverNoteDbContext context, string userId, CancellationToken cancellationToken = default)
        {
            // The texts as they are stored, and the files wherever they are. The search text of a note is made from its body, so it doesn't count.
            return (await context.Database.SqlQuery<UserUsage>($"""
                with recursive trashed as (
                    select id from projects where user_id = {userId} and is_deleted
                    union
                    select p.id from projects p join trashed t on p.parent_id = t.id where p.user_id = {userId}
                ),
                live_notebooks as (select id, is_inbox, name, description from notebooks where user_id = {userId}),
                live_notes as (select id, title, body from notes where user_id = {userId} and not is_deleted),
                live_projects as (select name, description from projects where user_id = {userId} and id not in (select id from trashed)),
                live_tasks as (select title, description from project_tasks where user_id = {userId} and not is_deleted
                    and (project_id is null or project_id not in (select id from trashed))),
                sizes as (
                    select octet_length(coalesce(name, '')) + octet_length(coalesce(description, ''))::bigint as size from live_notebooks
                    union all select octet_length(coalesce(title, '')) + octet_length(coalesce(body, ''))::bigint from live_notes
                    union all select octet_length(coalesce(name, '')) + octet_length(coalesce(description, ''))::bigint from live_projects
                    union all select octet_length(coalesce(title, '')) + octet_length(coalesce(description, ''))::bigint from live_tasks
                    union all select size from note_files where user_id = {userId} and note_id in (select id from live_notes)
                    union all select size from note_recordings where user_id = {userId} and note_id in (select id from live_notes)
                    union all select size from pictures where user_id = {userId}
                        and (object_id in (select id from live_notes) or object_id in (select id from live_notebooks))
                )
                select (select count(*) from live_notebooks where not is_inbox)::int as "Notebooks",
                    (select count(*) from live_notes)::int as "Notes",
                    (select count(*) from live_projects)::int as "Projects",
                    (select count(*) from live_tasks)::int as "Tasks",
                    (select coalesce(sum(size), 0) from sizes)::bigint as "Bytes"
                """).ToListAsync(cancellationToken))[0];
        }
    }

    /// <summary>
    /// The limits of one user, from all of their roles. What isn't in it has no limit.
    /// </summary>
    public class AccountLimits
    {
        private readonly Dictionary<Limit, int> _values;

        public AccountLimits(IEnumerable<Role> roles)
        {
            var list = roles.ToList();
            _values = Enum.GetValues<Limit>().Select(x => (Limit: x, Value: GetHighest(list, x))).Where(x => x.Value != null).ToDictionary(x => x.Limit, x => x.Value.Value);
        }

        // The most generous role counts, and a role that says nothing doesn't
        private static int? GetHighest(List<Role> roles, Limit limit)
        {
            var values = roles.Select(x => x.IsAdministrator ? Role.NO_LIMIT : x.GetLimit(limit)).Where(x => x != null).ToList();
            return values.Contains(Role.NO_LIMIT) ? null : values.Max();
        }

        public bool IsEmpty => _values.Count == 0;

        /// <returns>Null for no limit</returns>
        public int? Get(Limit limit) => _values.TryGetValue(limit, out var value) ? value : null;

        private long GetMaximum(Limit limit) => Get(limit) is { } value ? limit == Limit.Megabytes ? value * UserUsage.MEGABYTE : value : long.MaxValue;

        /// <summary>Has more than the limit. Exactly at the limit isn't over it.</summary>
        public bool IsOver(Limit limit, UserUsage usage) => usage.Get(limit) > GetMaximum(limit);

        /// <summary>Nothing can be added anymore</summary>
        public bool IsFull(Limit limit, UserUsage usage) => usage.Get(limit) >= GetMaximum(limit);

        public static async Task<AccountLimits> Read(ForeverNoteDbContext context, string userId, CancellationToken cancellationToken = default)
        {
            var roleIds = await context.Set<User>().Where(x => x.Id == userId).Select(x => x.RoleIds).FirstOrDefaultAsync(cancellationToken) ?? [];
            return new AccountLimits(await context.Set<Role>().AsNoTracking().Where(x => x.Id == Role.USER_ID || roleIds.Contains(x.Id)).ToListAsync(cancellationToken));
        }

        public string GetText(Limit limit) => limit == Limit.Megabytes
            ? $"{Get(limit).Value.ToString("#,0", CultureInfo.InvariantCulture)} MB"
            : $"{Get(limit).Value.ToString("#,0", CultureInfo.InvariantCulture)} {(Get(limit) == 1 ? limit.ToString().ToLowerInvariant()[..^1] : limit.ToString().ToLowerInvariant())}";

        public LimitException GetError(Limit limit) => new(limit == Limit.Megabytes
            ? $"You use more than your limit of {GetText(limit)}. You can't add, restore or change texts and files until you use less: delete something first, or make a text so much shorter that you are under the limit. What is in the trash doesn't count."
            : $"Your limit is {GetText(limit)}, and this would be more. Delete something first. What is in the trash doesn't count.");
    }

    /// <summary>
    /// Compares what someone has before and after a change with their limits
    /// </summary>
    internal class LimitCheck
    {
        private static readonly string[] _texts = [nameof(Note.Title), nameof(Note.Body), nameof(Notebook.Name), nameof(Notebook.Description)];

        private readonly ForeverNoteDbContext _context;
        private readonly string _userId;
        private readonly AccountLimits _limits;
        private readonly HashSet<Limit> _added;
        private UserUsage _before;
        private bool _changesText;

        private LimitCheck(ForeverNoteDbContext context, string userId, AccountLimits limits, HashSet<Limit> added)
        {
            _context = context;
            _userId = userId;
            _limits = limits;
            _added = added;
        }

        private static Limit? GetLimit(object entity) => entity switch
        {
            // The app makes it by itself
            Notebook { IsInbox: true } => null,
            Notebook => Limit.Notebooks,
            Note => Limit.Notes,
            Project => Limit.Projects,
            ProjectTask => Limit.Tasks,
            NoteFile or NoteRecording or Picture => Limit.Megabytes,
            _ => null,
        };

        private static bool IsRelevant(EntityEntry entry) => entry.State switch
        {
            EntityState.Added => true,
            EntityState.Modified => entry.Properties.Any(x => x.IsModified && (x.Metadata.Name == nameof(ITrashable.IsDeleted) || _texts.Contains(x.Metadata.Name))),
            _ => false,
        };

        private static List<EntityEntry> GetEntries(ForeverNoteDbContext context) =>
            context.ChangeTracker.Entries().Where(x => GetLimit(x.Entity) != null && IsRelevant(x)).ToList();

        /// <summary>
        /// Whether these changes have something to do with a limit, unlike pinning a note. Ask this before who the user is: what a
        /// request does in the background, like sending an email, goes on after it ended, and then that isn't known anymore.
        /// </summary>
        public static bool IsNeeded(ForeverNoteDbContext context) => GetEntries(context).Count > 0;

        /// <returns>Null when the user has no limits</returns>
        public static async Task<LimitCheck> Create(ForeverNoteDbContext context, string userId, CancellationToken cancellationToken)
        {
            var limits = await AccountLimits.Read(context, userId, cancellationToken);
            return limits.IsEmpty ? null : new LimitCheck(context, userId, limits, GetEntries(context).Where(x => x.State == EntityState.Added).Select(x => GetLimit(x.Entity).Value).ToHashSet());
        }

        /// <summary>
        /// Within the transaction of the changes
        /// </summary>
        public async Task Start(CancellationToken cancellationToken)
        {
            // One at a time for each user, so two that are sent at once don't both take the last place
            _ = await _context.Database.ExecuteSqlAsync($"select pg_advisory_xact_lock(hashtextextended({"limit " + _userId}, 0))", cancellationToken);
            _before = await UserUsage.Read(_context, _userId, cancellationToken);
            if (!_limits.IsOver(Limit.Megabytes, _before))
                return;

            foreach (var entry in GetEntries(_context).Where(x => x.State == EntityState.Modified))
            {
                // The entity can be one that was read before, so only the database knows what it was
                var stored = await entry.GetDatabaseValuesAsync(cancellationToken);
                _changesText |= stored != null && entry.Properties.Where(x => x.IsModified && _texts.Contains(x.Metadata.Name))
                    .Any(x => WithoutChecks(x.CurrentValue as string) != WithoutChecks(stored[x.Metadata] as string));
            }
        }

        // Finishing something is always possible, also a line of a checklist. See NoteBody.
        private static string WithoutChecks(string text) => (text ?? "").Replace(" class=\"checked\"", "").Replace(" class=\"\"", "");

        /// <summary>
        /// After the changes, that are undone when this throws
        /// </summary>
        public async Task Finish(CancellationToken cancellationToken)
        {
            var after = await UserUsage.Read(_context, _userId, cancellationToken);
            foreach (var limit in Enum.GetValues<Limit>().Where(x => x != Limit.Megabytes && after.Get(x) > _before.Get(x) && _limits.IsOver(x, after)))
            {
                // Restoring can go over the limit once, and nothing more after that
                if (_added.Contains(limit) || _limits.IsOver(limit, _before))
                    throw _limits.GetError(limit);
            }

            // The size can go over the limit once too, because nobody knows how large something is before saving it
            if (_limits.IsOver(Limit.Megabytes, _before) && _limits.IsOver(Limit.Megabytes, after) && (_added.Count > 0 || _changesText || IsRestored(after)))
                throw _limits.GetError(Limit.Megabytes);
        }

        private bool IsRestored(UserUsage after) => after.Notes > _before.Notes || after.Projects > _before.Projects || after.Tasks > _before.Tasks;
    }
}
