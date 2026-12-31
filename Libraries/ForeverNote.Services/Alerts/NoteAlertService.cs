using ForeverNote.Core.Data.Postgres;
using ForeverNote.Core.Domain.Messages;
using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ForeverNote.Services.Alerts
{
    /// <summary>
    /// The alerts of the notes. An alert goes off when its time has come, and someone asks: a page that is open in a browser
    /// (alerts.js), the browser plugin (background.js), or AlertBackgroundService. The browser says so when it showed the alert; if none does, it is emailed.
    /// Alerts of notes in the trash wait until the note is restored.
    /// </summary>
    public class NoteAlertService
    {
        public const int MAX_MESSAGE_LENGTH = 500;

        private readonly ForeverNoteDbContext _context;
        private readonly EmailQueue _emailQueue;
        /// <summary>How long a browser has to show it. A page in the background may only look once a minute.</summary>
        private readonly TimeSpan _browserTime;

        public NoteAlertService(ForeverNoteDbContext context, EmailQueue emailQueue, IConfiguration configuration)
        {
            _context = context;
            _emailQueue = emailQueue;
            _browserTime = TimeSpan.FromSeconds(configuration.GetValue("Alerts:EmailAfterSeconds", 120));
        }

        private DbSet<NoteAlert> Alerts => _context.Set<NoteAlert>();

        private IQueryable<NoteAlert> ActiveAlerts => Alerts.AsNoTracking()
            .Where(x => _context.Set<Note>().Any(note => note.Id == x.NoteId && !note.IsDeleted));

        /// <summary>
        /// The alerts of a note: the ones that still go off first
        /// </summary>
        public async Task<IList<NoteAlert>> GetAlerts(string noteId)
        {
            return Sort(await Alerts.AsNoTracking().Where(x => x.NoteId == noteId).ToListAsync());
        }

        /// <summary>
        /// The alerts of all notes that aren't in the trash, with the titles of the notes
        /// </summary>
        public async Task<IList<(NoteAlert Alert, string Title)>> GetAllAlerts()
        {
            var alerts = Sort(await ActiveAlerts.ToListAsync());
            var titles = await GetTitles(alerts);
            return alerts.Select(x => (x, titles.GetValueOrDefault(x.NoteId))).ToList();
        }

        private static List<NoteAlert> Sort(List<NoteAlert> alerts)
        {
            return alerts.OrderBy(x => x.NextOnUtc ?? DateTime.MaxValue).ThenByDescending(x => x.RangOnUtc).ThenBy(x => x.Id).ToList();
        }

        private async Task<Dictionary<string, string>> GetTitles(IEnumerable<NoteAlert> alerts)
        {
            var ids = alerts.Select(x => x.NoteId).Distinct().ToList();
            return await _context.Set<Note>().Where(x => ids.Contains(x.Id)).Select(x => new { x.Id, x.Title }).ToDictionaryAsync(x => x.Id, x => x.Title);
        }

        public async Task<NoteAlert> GetAlert(string id) => await Alerts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);

        /// <summary>
        /// Adds an alert, or changes one
        /// </summary>
        /// <param name="alert">With its id, note, message, delivery and repeat</param>
        /// <param name="time">On the clock of the time zone</param>
        /// <returns>What is wrong, or null when it is saved</returns>
        public async Task<string> Save(NoteAlert alert, DateTime time, string timeZoneId)
        {
            if (!TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId ?? "", out var timeZone))
                return "The time zone of your browser isn't known.";
            if (time.Year is < 2000 or > 2999)
                return "Enter a date and a time.";
            if (!string.IsNullOrEmpty(alert.Repeat) && !NoteAlertTime.IsRepeat(alert.Repeat))
                return "Choose one of the ways to repeat.";
            if (!Enum.IsDefined(alert.Delivery))
                return "Choose how to tell you.";

            alert.Repeat = string.IsNullOrEmpty(alert.Repeat) ? null : alert.Repeat;
            // Postgres text can't contain \0
            alert.Message = alert.Message?.Replace("\0", "").Trim();
            if (alert.Message?.Length > MAX_MESSAGE_LENGTH)
                alert.Message = alert.Message[..MAX_MESSAGE_LENGTH];

            var utc = NoteAlertTime.ToUtc(time, timeZone);
            var old = await GetAlert(alert.Id);
            if (old != null && old.NextOnUtc == utc && old.Repeat == alert.Repeat)
            {
                // Only the rest was changed, so keep counting from the first time
                _ = await Alerts.Where(x => x.Id == old.Id).ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.Message, alert.Message)
                    .SetProperty(x => x.Delivery, alert.Delivery)
                    .SetProperty(x => x.UpdatedOnUtc, DateTime.UtcNow));
                return null;
            }

            if (utc <= DateTime.UtcNow)
                return "This time has already passed.";
            alert.StartOnUtc = utc;
            alert.NextOnUtc = utc;
            alert.TimeZoneId = timeZoneId;
            alert.CreatedOnUtc = old?.CreatedOnUtc ?? DateTime.UtcNow;
            alert.UpdatedOnUtc = DateTime.UtcNow;
            // It starts over: nothing is left of when it last went off
            _ = _context.Update(alert).State = old == null ? EntityState.Added : EntityState.Modified;
            try
            {
                _ = await _context.SaveChangesAsync();
            }
            finally
            {
                _context.ChangeTracker.Clear();
            }
            return null;
        }

        public Task Remove(string id) => Alerts.Where(x => x.Id == id).ExecuteDeleteAsync();

        /// <summary>
        /// Lets the alerts go off of which the time has come
        /// </summary>
        public async Task RingDue()
        {
            var now = DateTime.UtcNow;
            foreach (var alert in await ActiveAlerts.Where(x => x.NextOnUtc <= now).ToListAsync())
            {
                // When the app was off for a while, a browser still gets its time
                DateTime? emailOn = alert.Delivery switch
                {
                    NoteAlertDelivery.BrowserOrEmail => now + _browserTime,
                    NoteAlertDelivery.Browser => null,
                    _ => now,
                };
                // Missed ones go off once
                var next = NoteAlertTime.GetNext(alert.StartOnUtc, alert.TimeZoneId, alert.Repeat, now);
                // Only one of the pages and the background service gets past the condition
                _ = await Alerts.Where(x => x.Id == alert.Id && x.NextOnUtc == alert.NextOnUtc).ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.RangOnUtc, alert.NextOnUtc)
                    .SetProperty(x => x.NextOnUtc, next)
                    .SetProperty(x => x.IsRinging, alert.Delivery != NoteAlertDelivery.Email)
                    .SetProperty(x => x.ShownOnUtc, (DateTime?)null)
                    .SetProperty(x => x.EmailTryOnUtc, emailOn)
                    .SetProperty(x => x.EmailedOnUtc, (DateTime?)null)
                    .SetProperty(x => x.EmailError, (string)null));
            }
        }

        /// <summary>
        /// Lets the alerts go off of which the time has come, and gives the ones that weren't dismissed
        /// </summary>
        public async Task<RingingAlerts> Poll()
        {
            await RingDue();
            var next = await ActiveAlerts.MinAsync(x => x.NextOnUtc);
            var alerts = await ActiveAlerts.Where(x => x.IsRinging).OrderBy(x => x.RangOnUtc).ToListAsync();
            var titles = await GetTitles(alerts);
            return new RingingAlerts(
                next == null ? null : Math.Max(0, (next.Value - DateTime.UtcNow).TotalMilliseconds),
                alerts.Select(x => new RingingAlert(
                    x.Id,
                    x.RangOnUtc.Value.Ticks.ToString(CultureInfo.InvariantCulture),
                    x.NoteId,
                    titles.GetValueOrDefault(x.NoteId) is var title && string.IsNullOrWhiteSpace(title) ? "(no title)" : title,
                    x.Message ?? "",
                    x.RangOnUtc.Value,
                    x.ShownOnUtc != null,
                    x.EmailError)).ToList());
        }

        /// <param name="ring">The one of <see cref="RingingAlert"/></param>
        public static DateTime? GetTime(long ring)
        {
            return ring >= 0 && ring <= DateTime.MaxValue.Ticks ? new DateTime(ring, DateTimeKind.Utc) : null;
        }

        /// <summary>
        /// A browser showed the alert, so it isn't emailed anymore, unless that was asked too
        /// </summary>
        public async Task SetShown(string id, DateTime rangOnUtc)
        {
            // Together, so it can't be emailed in between
            var now = DateTime.UtcNow;
            _ = await Alerts.Where(x => x.Id == id && x.RangOnUtc == rangOnUtc).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.ShownOnUtc, x => x.ShownOnUtc ?? now)
                .SetProperty(x => x.EmailTryOnUtc, x => x.Delivery == NoteAlertDelivery.BrowserOrEmail ? null : x.EmailTryOnUtc));
        }

        public async Task Dismiss(string id, DateTime rangOnUtc)
        {
            _ = await Alerts.Where(x => x.Id == id && x.RangOnUtc == rangOnUtc).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.IsRinging, false)
                .SetProperty(x => x.EmailTryOnUtc, x => x.Delivery == NoteAlertDelivery.BrowserOrEmail ? null : x.EmailTryOnUtc));
        }

        /// <summary>
        /// Puts the emails that are due in the queue, for all users: to the address that they sign in with. Only when there is one administrator, that
        /// one gets them at the address on the Settings page: it can't be the address of several people.
        /// </summary>
        public async Task QueueEmails(CancellationToken cancellationToken = default)
        {
            var now = DateTime.UtcNow;
            var alerts = await ActiveAlerts.Where(x => x.EmailTryOnUtc <= now).OrderBy(x => x.EmailTryOnUtc).ToListAsync(cancellationToken);
            if (alerts.Count == 0)
                return;
            var titles = await GetTitles(alerts);
            var userIds = alerts.Select(x => x.UserId).Distinct().ToList();
            var users = await _context.Set<User>().AsNoTracking().Where(x => userIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, cancellationToken);
            var administratorIds = await _context.Set<User>().Where(x => x.Active && !x.Deleted && x.RoleIds.Contains(Role.ADMINISTRATOR_ID)).Select(x => x.Id).Take(2).ToListAsync(cancellationToken);
            var onlyAdministratorId = administratorIds.Count == 1 ? administratorIds[0] : null;
            foreach (var alert in alerts)
            {
                // Together, so it is in the queue exactly once
                await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
                var isTaken = await Alerts.Where(x => x.Id == alert.Id && x.EmailTryOnUtc == alert.EmailTryOnUtc)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.EmailTryOnUtc, (DateTime?)null), cancellationToken) > 0;
                // Someone who can't sign in anymore also gets no emails
                if (isTaken && users.GetValueOrDefault(alert.UserId) is { Active: true, Deleted: false } user)
                {
                    var error = await _emailQueue.Add(QueuedEmailKind.Alert, GetSubject(titles.GetValueOrDefault(alert.NoteId)), GetText(alert),
                        user.Id == onlyAdministratorId ? null : user.Email, user.Id, alert.Id, startsNow: false);
                    // Then the pages show it, also when it was only for email
                    if (error != null)
                        _ = await Alerts.Where(x => x.Id == alert.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.EmailError, error).SetProperty(x => x.IsRinging, true), cancellationToken);
                }
                await transaction.CommitAsync(cancellationToken);
            }
            _emailQueue.Start();
        }

        // Not when it went off again or was changed since
        private IQueryable<NoteAlert> GetAlertOf(QueuedEmail email) => Alerts.Where(x => x.Id == email.SourceId && x.RangOnUtc <= email.CreatedOnUtc);

        /// <summary>
        /// Whether nobody saw the alert in the meantime, and the note isn't in the trash
        /// </summary>
        internal Task<bool> NeedsEmail(QueuedEmail email)
        {
            return GetAlertOf(email).AnyAsync(x => (x.Delivery != NoteAlertDelivery.BrowserOrEmail || x.IsRinging && x.ShownOnUtc == null)
                && _context.Set<Note>().Any(note => note.Id == x.NoteId && !note.IsDeleted));
        }

        /// <param name="error">Null when it was sent</param>
        internal async Task SetEmailResult(QueuedEmail email, string error)
        {
            var isFirstTry = email.SentTries == 0;
            if (error == null)
                _ = await GetAlertOf(email).ExecuteUpdateAsync(s => s.SetProperty(x => x.EmailedOnUtc, DateTime.UtcNow).SetProperty(x => x.EmailError, (string)null));
            else
                // Then the pages show it, also when it was only for email
                _ = await GetAlertOf(email).ExecuteUpdateAsync(s => s.SetProperty(x => x.EmailError, error).SetProperty(x => x.IsRinging, x => x.IsRinging || isFirstTry));
        }

        private static string GetSubject(string title) => "Alert: " + (string.IsNullOrWhiteSpace(title) ? "a note without a title" : title);

        // Not the text of the note: that stays in the app
        private static string GetText(NoteAlert alert)
        {
            var timeZone = TimeZoneInfo.TryFindSystemTimeZoneById(alert.TimeZoneId ?? "", out var found) ? found : TimeZoneInfo.Utc;
            var time = TimeZoneInfo.ConvertTimeFromUtc(alert.RangOnUtc.Value, timeZone).ToString("dddd, MMMM d, yyyy 'at' h:mm tt", CultureInfo.InvariantCulture);
            return (string.IsNullOrEmpty(alert.Message) ? "" : alert.Message + "\n\n") + time
                + (NoteAlertTime.Describe(alert.Repeat) is { } repeat ? $" ({repeat.ToLowerInvariant()})" : "") + "\n";
        }
    }
}
