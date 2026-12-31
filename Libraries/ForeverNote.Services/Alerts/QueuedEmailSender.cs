using ForeverNote.Core.Data.Postgres;
using ForeverNote.Core.Domain.Messages;
using ForeverNote.Core.Domain.Tasks;
using ForeverNote.Core.Domain.Users;
using ForeverNote.Services.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace ForeverNote.Services.Alerts
{
    /// <summary>
    /// Sends the emails of the <see cref="EmailQueue"/>, and tries again when the mail server has a problem
    /// </summary>
    public class QueuedEmailSender
    {
        // Each can take half a minute when the server doesn't answer. The rest waits for the next run.
        private const int MAX_FAILURES = 3;

        // One at a time. The conditions of the updates are for another instance of the app.
        private static readonly SemaphoreSlim _lock = new(1, 1);

        private readonly ForeverNoteDbContext _context;
        private readonly EmailQueue _queue;
        private readonly EmailSender _emailSender;
        private readonly NoteAlertService _alertService;
        private readonly ILogger<QueuedEmailSender> _logger;

        public QueuedEmailSender(ForeverNoteDbContext context, EmailQueue queue, EmailSender emailSender, NoteAlertService alertService, ILogger<QueuedEmailSender> logger)
        {
            _context = context;
            _queue = queue;
            _emailSender = emailSender;
            _alertService = alertService;
            _logger = logger;
        }

        private IQueryable<QueuedEmail> Waiting => _context.Set<QueuedEmail>().AsNoTracking().Where(x => x.SentOnUtc == null && x.FailedOnUtc == null);

        /// <summary>
        /// Whether the schedule task isn't turned off: then the emails wait
        /// </summary>
        public async Task<bool> IsEnabled()
        {
            var type = ScheduleTaskRegistration.GetTypeName(typeof(SendEmailsScheduleTask));
            return !await _context.Set<ScheduleTask>().AnyAsync(x => x.Type == type && !x.Enabled);
        }

        public async Task SendDue()
        {
            await _lock.WaitAsync();
            try
            {
                await CleanUp();
                var failures = 0;
                while (failures < MAX_FAILURES && _emailSender.IsSetUp)
                {
                    var now = DateTime.UtcNow;
                    var email = await Waiting.Where(x => x.ExpiresOnUtc > now && (x.DontSendBeforeDateUtc == null || x.DontSendBeforeDateUtc <= now))
                        .OrderByDescending(x => x.PriorityId).ThenBy(x => x.CreatedOnUtc).FirstOrDefaultAsync();
                    if (email == null)
                        return;
                    failures = await Send(email) ? 0 : failures + 1;
                }
            }
            finally
            {
                _ = _lock.Release();
            }
        }

        private async Task CleanUp()
        {
            var now = DateTime.UtcNow;
            _ = await Waiting.Where(x => x.ExpiresOnUtc <= now).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.FailedOnUtc, now)
                .SetProperty(x => x.LastError, x => x.LastError ?? "It wasn't sent in time.")
                .SetProperty(x => x.Subject, (string)null)
                .SetProperty(x => x.Body, (string)null));
            var oldest = now.AddDays(-EmailQueue.KEEP_DAYS);
            _ = await _context.Set<QueuedEmail>().Where(x => (x.SentOnUtc != null || x.FailedOnUtc != null) && x.CreatedOnUtc < oldest).ExecuteDeleteAsync();
        }

        /// <returns>False when there is a problem with sending</returns>
        private async Task<bool> Send(QueuedEmail email)
        {
            var row = _context.Set<QueuedEmail>().Where(x => x.Id == email.Id);
            var tries = email.SentTries + 1;
            var retryOn = DateTime.UtcNow.AddMinutes(tries switch { 1 => 1, 2 => 5, 3 => 15, _ => 60 });
            // Before sending, so it isn't sent all the time when something goes wrong after it
            if (await row.Where(x => x.SentTries == email.SentTries && x.SentOnUtc == null).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.SentTries, tries)
                .SetProperty(x => x.DontSendBeforeDateUtc, retryOn)) == 0)
            {
                return true;
            }
            if (!await IsNeeded(email))
            {
                _ = await row.ExecuteDeleteAsync();
                return true;
            }

            string body;
            try
            {
                body = _queue.GetBody(email);
            }
            catch (CryptographicException)
            {
                await SetFailed("It can't be read anymore, because the app was moved.");
                return true;
            }

            if (await _emailSender.Send(new(email.Subject ?? "", body, email.IsHtml), email.To) is { } error)
            {
                _logger.LogWarning("Could not send email {Id} ({Kind}): {Error}", email.Id, email.Kind, error);
                _ = await row.ExecuteUpdateAsync(s => s.SetProperty(x => x.LastError, error));
                if (email.Kind == QueuedEmailKind.Alert)
                    await _alertService.SetEmailResult(email, error);
                return false;
            }

            var now = DateTime.UtcNow;
            _ = await row.ExecuteUpdateAsync(s => s
                .SetProperty(x => x.SentOnUtc, now)
                .SetProperty(x => x.DontSendBeforeDateUtc, (DateTime?)null)
                .SetProperty(x => x.LastError, (string)null)
                .SetProperty(x => x.Subject, (string)null)
                .SetProperty(x => x.Body, (string)null));
            if (email.Kind == QueuedEmailKind.Alert)
                await _alertService.SetEmailResult(email, null);
            // Nobody is deleted because of an email that is still waiting
            if (email.Kind == QueuedEmailKind.Inactivity)
                _ = await _context.Set<User>().Where(x => x.Id == email.UserId && x.InactivityDeleteOnUtc != null).ExecuteUpdateAsync(s => s.SetProperty(x => x.InactivityEmailedOnUtc, now));
            return true;

            Task<int> SetFailed(string reason) => row.ExecuteUpdateAsync(s => s
                .SetProperty(x => x.FailedOnUtc, DateTime.UtcNow)
                .SetProperty(x => x.LastError, reason)
                .SetProperty(x => x.Subject, (string)null)
                .SetProperty(x => x.Body, (string)null));
        }

        /// <summary>
        /// It can have waited for hours
        /// </summary>
        private async Task<bool> IsNeeded(QueuedEmail email)
        {
            if (email.UserId != null)
            {
                var user = await _context.Set<User>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == email.UserId);
                if (user is not { Active: true, Deleted: false } || email.Kind == QueuedEmailKind.Inactivity && user.InactivityDeleteOnUtc == null)
                    return false;
            }
            return email.Kind != QueuedEmailKind.Alert || await _alertService.NeedsEmail(email);
        }
    }
}
