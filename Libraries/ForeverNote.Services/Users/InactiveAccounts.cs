using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Common;
using ForeverNote.Core.Domain.Messages;
using ForeverNote.Core.Domain.Users;
using ForeverNote.Services.Alerts;
using ForeverNote.Services.Configuration;
using Microsoft.Extensions.Logging;
using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace ForeverNote.Services.Users
{
    /// <summary>
    /// Emails who doesn't use their account anymore, and deletes it in the end. Nobody loses an account without having got
    /// emails about it: when those can't be sent, it stays.
    /// </summary>
    public class InactiveAccounts
    {
        public const int DAYS_BETWEEN_EMAILS = 14;

        /// <summary>From the first email on, however long the account wasn't used already</summary>
        public const int MIN_DAYS = 30;

        // When the last email is older, the emails didn't work for a while, and it starts again
        private const int MAX_DAYS_SINCE_EMAIL = 21;

        // When the app didn't run for longer, they couldn't sign in to keep the account
        private const int MAX_DAYS_OFF = 3;

        // Over before the next run, that tries it again
        private static readonly TimeSpan _maxDelay = TimeSpan.FromHours(20);

        private readonly IRepository<User> _userRepository;
        private readonly ISettingService _settingService;
        private readonly AccountRegistration _registration;
        private readonly AccountDeletion _accountDeletion;
        private readonly EmailQueue _emailQueue;
        private readonly NoteAppSettings _noteAppSettings;
        private readonly ILogger<InactiveAccounts> _logger;

        public InactiveAccounts(IRepository<User> userRepository, ISettingService settingService, AccountRegistration registration, AccountDeletion accountDeletion,
            EmailQueue emailQueue, NoteAppSettings noteAppSettings, ILogger<InactiveAccounts> logger)
        {
            _userRepository = userRepository;
            _settingService = settingService;
            _registration = registration;
            _accountDeletion = accountDeletion;
            _emailQueue = emailQueue;
            _noteAppSettings = noteAppSettings;
            _logger = logger;
        }

        public InactivitySettings Settings => _settingService.LoadSetting<InactivitySettings>();

        /// <returns>What is wrong, or null when it is saved</returns>
        public async Task<string> Save(InactivitySettings settings)
        {
            if (settings.InactiveMonths < 1 || settings.DeleteMonths > InactivitySettings.MAX_MONTHS)
                return $"Enter a number of months from 1 to {InactivitySettings.MAX_MONTHS}.";
            // So there is time for the emails
            if (settings.DeleteMonths <= settings.InactiveMonths)
                return "Deleting has to be at least a month after the first email.";
            await _settingService.SaveSetting(settings);
            return null;
        }

        /// <summary>
        /// Queues the emails that are due, and deletes the accounts that got them and still weren't used
        /// </summary>
        /// <param name="lastRunUtc">When this was done before, or null</param>
        public async Task Check(DateTime? lastRunUtc)
        {
            var settings = Settings;
            // The emails have a link to the app
            if (!settings.IsEnabled || !_registration.ChecksEmail)
                return;

            var now = DateTime.UtcNow;
            if (!(lastRunUtc > now.AddDays(-MAX_DAYS_OFF)))
            {
                var earliest = RoundUp(now.AddDays(DAYS_BETWEEN_EMAILS));
                await _userRepository.UpdateManyAsync(x => x.InactivityDeleteOnUtc < earliest, UpdateBuilder<User>.Create().Set(x => x.InactivityDeleteOnUtc, earliest));
            }

            var inactiveSince = now.AddMonths(-settings.InactiveMonths);
            var users = _userRepository.Table.Where(x => x.Active && x.LastActivityDateUtc <= inactiveSince).ToList();
            foreach (var user in users.Where(settings.IsInactive))
            {
                try
                {
                    await Check(user, settings);
                }
                catch (Exception exception)
                {
                    // The others still have to get theirs
                    _logger.LogError(exception, "Could not check the inactive account {Id}", user.Id);
                }
            }
        }

        private async Task Check(User user, InactivitySettings settings)
        {
            var now = DateTime.UtcNow;
            var deleteOn = RoundUp(user.LastActivityDateUtc.AddMonths(settings.DeleteMonths));
            // A promise in an email stays, also when the settings changed
            if (user.InactivityDeleteOnUtc > deleteOn)
                deleteOn = user.InactivityDeleteOnUtc.Value;

            var isWarned = user.InactivityDeleteOnUtc != null && user.InactivityEmailedOnUtc > now.AddDays(-MAX_DAYS_SINCE_EMAIL);
            if (isWarned && deleteOn <= now)
            {
                if (await _accountDeletion.DeleteInactive(user) is { } error)
                    _logger.LogInformation("The inactive account {Id} wasn't deleted: {Error}", user.Id, error);
                return;
            }

            // By date, because this doesn't run at the same time every day
            if (isWarned && user.InactivityEmailedOnUtc.Value.Date > now.Date.AddDays(-DAYS_BETWEEN_EMAILS))
                return;
            if (_emailQueue.IsWaiting(QueuedEmailKind.Inactivity, user.Id))
                return;
            var earliest = RoundUp(now.AddDays(MIN_DAYS));
            if (!isWarned && deleteOn < earliest)
                deleteOn = earliest;

            // First, because without it the email isn't sent. Not when they came back in the meantime. The queue sets when it was
            // emailed after sending it: until then nothing is deleted.
            await _userRepository.UpdateOneAsync(x => x.Id == user.Id && x.LastActivityDateUtc == user.LastActivityDateUtc,
                UpdateBuilder<User>.Create().Set(x => x.InactivityDeleteOnUtc, deleteOn));
            if (await AddEmail(user, deleteOn) is { } problem)
                _logger.LogError("Could not email the inactive account {Id}: {Error}", user.Id, problem);
        }

        private Task<string> AddEmail(User user, DateTime deleteOn)
        {
            var name = _noteAppSettings.AppName;
            var date = Format(deleteOn);
            return _emailQueue.Add(QueuedEmailKind.Inactivity, $"Your account at {name} will be deleted on {date}",
                $"You haven't used {name} since {Format(user.LastActivityDateUtc)}. Your account {user.Email} and all data in it will be deleted on {date}: " +
                "your notes, notebooks, projects, tasks and files. That can't be undone.\n\n" +
                $"To keep your account, sign in before that day:\n\n{_registration.Settings.Address}/login\n\n" +
                $"If you don't want to keep it, you don't have to do anything. Until then you get this email every {DAYS_BETWEEN_EMAILS / 7} weeks.\n", user.Email, user.Id, maxDelay: _maxDelay);
        }

        private static string Format(DateTime date) => date.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);

        // To noon in UTC, when the day of the email has started in nearly every time zone
        private static DateTime RoundUp(DateTime date) => date.AddHours(12).Date.AddHours(12);
    }
}
