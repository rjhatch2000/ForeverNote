using ForeverNote.Core.Data.Postgres;
using ForeverNote.Core.Domain.Reports;
using ForeverNote.Core.Domain.Users;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ForeverNote.Services.Reports
{
    /// <summary>What there was on one day, of all accounts or of one</summary>
    public record UsageDay(DateOnly Day, int Accounts, int Notebooks, int Notes, int Projects, int Tasks);

    /// <param name="Now">On the last day that was counted</param>
    /// <param name="Before">On its first day in the period</param>
    public record AccountUsage(string UserId, string Email, UsageCount Now, UsageCount Before);

    public enum UsageOrder { Email, Notebooks, Notes, Projects, Tasks }

    /// <summary>
    /// Counts what everyone has once in a while, and adds it up for the reports
    /// </summary>
    public class UsageReport
    {
        public const int PAGE_SIZE = 50;

        /// <summary>
        /// With fewer accounts, a total says a lot about one of them. Who can't see the counts of each account doesn't see it then.
        /// </summary>
        public const int MIN_ACCOUNTS = 5;

        private readonly ForeverNoteDbContext _context;

        public UsageReport(ForeverNoteDbContext context)
        {
            _context = context;
        }

        private IQueryable<UsageCount> Counts => _context.Set<UsageCount>().AsNoTracking();

        /// <summary>
        /// Counts for today, over what was counted earlier today. In one statement for all users, that only sees numbers.
        /// </summary>
        public Task Count()
        {
            // What is in a project in the trash isn't marked itself
            return _context.Database.ExecuteSqlRawAsync("""
                with recursive trashed as (
                    select id from projects where is_deleted
                    union
                    select p.id from projects p join trashed t on p.parent_id = t.id
                )
                insert into usage_counts (id, day, user_id, notebooks, notes, projects, tasks, created_on_utc, updated_on_utc)
                select replace(gen_random_uuid()::text, '-', ''), (now() at time zone 'utc')::date, u.id,
                    (select count(*) from notebooks x where x.user_id = u.id and not x.is_inbox),
                    (select count(*) from notes x where x.user_id = u.id and not x.is_deleted),
                    (select count(*) from projects x where x.user_id = u.id and x.id not in (select id from trashed)),
                    (select count(*) from project_tasks x where x.user_id = u.id and not x.is_deleted
                        and (x.project_id is null or x.project_id not in (select id from trashed))),
                    now(), now()
                from users u
                where not u.deleted and not u.is_system_account and (u.active or u.approval_asked_on_utc is null)
                on conflict (day, user_id) do update set notebooks = excluded.notebooks, notes = excluded.notes, projects = excluded.projects,
                    tasks = excluded.tasks, updated_on_utc = excluded.updated_on_utc
                """);
        }

        /// <summary>When it was counted last, or null</summary>
        public Task<DateTime?> GetLastTime() => Counts.MaxAsync(x => (DateTime?)x.UpdatedOnUtc);

        /// <param name="from">Null for everything</param>
        /// <param name="minAccounts">Leaves out the days with fewer</param>
        public async Task<IList<UsageDay>> GetTotals(DateOnly? from, int minAccounts = 1)
        {
            return await Counts.Where(x => from == null || x.Day >= from).GroupBy(x => x.Day).Where(x => x.Count() >= minAccounts).OrderBy(x => x.Key)
                .Select(x => new UsageDay(x.Key, x.Count(), x.Sum(y => y.Notebooks), x.Sum(y => y.Notes), x.Sum(y => y.Projects), x.Sum(y => y.Tasks)))
                .ToListAsync();
        }

        public async Task<IList<UsageDay>> GetDays(string userId, DateOnly? from)
        {
            return await Counts.Where(x => x.UserId == userId && (from == null || x.Day >= from)).OrderBy(x => x.Day)
                .Select(x => new UsageDay(x.Day, 1, x.Notebooks, x.Notes, x.Projects, x.Tasks)).ToListAsync();
        }

        /// <param name="page">From 1</param>
        public async Task<(IList<AccountUsage> Accounts, bool HasMore)> GetAccounts(DateOnly? from, UsageOrder order, int page)
        {
            var lastDay = await Counts.MaxAsync(x => (DateOnly?)x.Day);
            var query = from count in Counts.Where(x => x.Day == lastDay)
                        join user in _context.Set<User>().AsNoTracking() on count.UserId equals user.Id
                        where !user.Deleted
                        select new { Count = count, user.Email };
            var ordered = order switch
            {
                UsageOrder.Notebooks => query.OrderByDescending(x => x.Count.Notebooks).ThenBy(x => x.Email),
                UsageOrder.Notes => query.OrderByDescending(x => x.Count.Notes).ThenBy(x => x.Email),
                UsageOrder.Projects => query.OrderByDescending(x => x.Count.Projects).ThenBy(x => x.Email),
                UsageOrder.Tasks => query.OrderByDescending(x => x.Count.Tasks).ThenBy(x => x.Email),
                _ => query.OrderBy(x => x.Email),
            };
            var rows = await ordered.Skip((page - 1) * PAGE_SIZE).Take(PAGE_SIZE + 1).ToListAsync();

            var ids = rows.Take(PAGE_SIZE).Select(x => x.Count.UserId).ToList();
            var first = await Counts.Where(x => ids.Contains(x.UserId) && (from == null || x.Day >= from))
                .Where(x => !Counts.Any(y => y.UserId == x.UserId && y.Day < x.Day && (from == null || y.Day >= from))).ToDictionaryAsync(x => x.UserId);
            return (rows.Take(PAGE_SIZE).Select(x => new AccountUsage(x.Count.UserId, x.Email, x.Count, first.GetValueOrDefault(x.Count.UserId, x.Count))).ToList(), rows.Count > PAGE_SIZE);
        }
    }
}
