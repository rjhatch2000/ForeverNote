using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Common;
using ForeverNote.Core.Domain.Messages;
using ForeverNote.Core.Domain.Users;
using ForeverNote.Services.Alerts;
using ForeverNote.Services.Configuration;
using MimeKit;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ForeverNote.Services.Users
{
    /// <summary>
    /// Makes new accounts: with an invitation, or by the person on the Register page
    /// </summary>
    public class AccountRegistration
    {
        public const int INVITATION_DAYS = 7;
        public const int LINK_HOURS = 24;
        /// <summary>For each user in a day, so nobody can send lots of emails with it. Who manages accounts has no limit.</summary>
        public const int MAX_INVITATIONS = 10;

        // For all visitors together, in an hour
        private const int MAX_REGISTRATIONS = 30;
        private const int MINUTES_BETWEEN_LINKS = 5;
        private const int KEEP_DAYS = 365;
        private const string CHARACTERS = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
        private const int LENGTH = 43;
        private const string TOO_MANY = "Too many people are registering right now. Try it again in an hour.";
        private const string BAD_EMAIL = "Enter an email address.";
        private const string EXISTS = "There is already an account with this email.";

        // One at a time, so two requests don't both add the same email, or use the same link
        private static readonly SemaphoreSlim _lock = new(1, 1);

        private readonly IRepository<User> _userRepository;
        private readonly IRepository<Invitation> _invitationRepository;
        private readonly IUserService _userService;
        private readonly RoleService _roleService;
        private readonly ISettingService _settingService;
        private readonly EmailSender _emailSender;
        private readonly EmailQueue _emailQueue;
        private readonly UserSettings _userSettings;
        private readonly NoteAppSettings _noteAppSettings;

        public AccountRegistration(IRepository<User> userRepository, IRepository<Invitation> invitationRepository, IUserService userService, RoleService roleService,
            ISettingService settingService, EmailSender emailSender, EmailQueue emailQueue, UserSettings userSettings, NoteAppSettings noteAppSettings)
        {
            _userRepository = userRepository;
            _invitationRepository = invitationRepository;
            _userService = userService;
            _roleService = roleService;
            _settingService = settingService;
            _emailSender = emailSender;
            _emailQueue = emailQueue;
            _userSettings = userSettings;
            _noteAppSettings = noteAppSettings;
        }

        public RegistrationSettings Settings => _settingService.LoadSetting<RegistrationSettings>();

        /// <summary>
        /// Whether the address is checked with a link in an email. Without an email account the app can't do that.
        /// </summary>
        public bool ChecksEmail => _emailSender.IsSetUp && Settings.Address != null;

        /// <returns>What is wrong, or null when it is saved</returns>
        public async Task<string> Save(RegistrationSettings settings)
        {
            if (!Enum.IsDefined(settings.Mode))
                return "Choose who can register.";
            settings.Address = string.IsNullOrWhiteSpace(settings.Address) ? null : settings.Address.Trim().TrimEnd('/');
            if (settings.Address == null || !Uri.TryCreate(settings.Address, UriKind.Absolute, out var address)
                || address.Scheme is not ("http" or "https") || address.Query != "" || address.Fragment != "" || address.UserInfo != "")
            {
                return "Enter the address of the app, like https://notes.example.com.";
            }

            await _settingService.SaveSetting(settings);
            return null;
        }

        public bool CanInvite(User user) => _roleService.Can(user, Permission.InviteOthers);

        private bool CanManageAccounts(User user) => _roleService.Can(user, Permission.ManageAccounts);

        public string GetPasswordError(string password)
        {
            return (password ?? "").Length < _userSettings.PasswordMinLength ? $"Use at least {_userSettings.PasswordMinLength} characters." : null;
        }

        private static string Clean(string email) => (email ?? "").Trim().ToLowerInvariant();

        // Only the address, and not a name with an address
        private static bool IsEmail(string email) => email.Length <= 200 && MailboxAddress.TryParse(email, out var address) && address.Address == email && email.Contains('@');

        private static string GetHash(string code) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code ?? "")));

        #region Accounts

        // Within the lock
        private async Task<(User User, string Error)> Insert(string email, string password, bool isWaiting)
        {
            if (!IsEmail(email))
                return (null, BAD_EMAIL);
            if (GetPasswordError(password) is { } error)
                return (null, error);
            if (await _userService.GetUserByEmail(email) != null)
                return (null, EXISTS);

            var user = new User { Active = !isWaiting, ApprovalAskedOnUtc = isWaiting ? DateTime.UtcNow : null, Email = email, Username = email };
            UserPasswordHasher.SetPassword(user, password);
            await _userService.InsertUser(user);
            return (user, null);
        }

        public IList<User> GetWaiting()
        {
            return _userRepository.Table.Where(x => x.ApprovalAskedOnUtc != null && !x.Active && !x.Deleted).OrderBy(x => x.ApprovalAskedOnUtc).ToList();
        }

        /// <returns>The account, or null when nobody waits for this anymore</returns>
        public async Task<User> Approve(string id)
        {
            User user;
            await _lock.WaitAsync();
            try
            {
                user = GetWaiting().FirstOrDefault(x => x.Id == id);
                if (user == null)
                    return null;
                await _userRepository.UpdateOneAsync(x => x.Id == id, UpdateBuilder<User>.Create().Set(x => x.Active, true).Set(x => x.ApprovalAskedOnUtc, null)
                    .Set(x => x.LastActivityDateUtc, DateTime.UtcNow));
            }
            finally
            {
                _ = _lock.Release();
            }
            if (ChecksEmail)
                _ = await _emailQueue.Add(QueuedEmailKind.Approved, $"You can use {_noteAppSettings.AppName} now", $"Your account was approved. Sign in at {Settings.Address}/login\n", user.Email, user.Id);
            return user;
        }

        /// <summary>
        /// Deletes the account. It never signed in, so there is nothing else of it.
        /// </summary>
        public async Task<User> Decline(string id)
        {
            await _lock.WaitAsync();
            try
            {
                var user = GetWaiting().FirstOrDefault(x => x.Id == id);
                if (user != null)
                    await _userRepository.DeleteManyAsync(x => x.Id == id && !x.Active && x.ApprovalAskedOnUtc != null);
                return user;
            }
            finally
            {
                _ = _lock.Release();
            }
        }

        private async Task TellAdministrator(User user)
        {
            if (user.ApprovalAskedOnUtc != null && ChecksEmail)
                _ = await _emailQueue.Add(QueuedEmailKind.ApprovalAsked, $"{user.Email} wants to use {_noteAppSettings.AppName}", $"Approve or decline it at {Settings.Address}/settings/accounts\n", to: null);
        }

        #endregion

        #region Register page

        /// <summary>
        /// Makes the account at once, when the app can't check the address
        /// </summary>
        public async Task<(User User, string Error)> Register(string email, string password)
        {
            (User User, string Error) result;
            await _lock.WaitAsync();
            try
            {
                var mode = Settings.Mode;
                if (mode == RegistrationMode.Closed || ChecksEmail)
                    return (null, "Load the page again: the settings were changed.");
                var hourAgo = DateTime.UtcNow.AddHours(-1);
                if (_userRepository.Table.Count(x => x.CreatedOnUtc > hourAgo) >= MAX_REGISTRATIONS)
                    return (null, TOO_MANY);
                result = await Insert(Clean(email), password, isWaiting: mode == RegistrationMode.Approval);
            }
            finally
            {
                _ = _lock.Release();
            }
            if (result.User != null)
                await TellAdministrator(result.User);
            return result;
        }

        /// <summary>
        /// Emails a link to make the account with. Who has an account gets another email, so the page doesn't tell who has one.
        /// </summary>
        /// <returns>What is wrong, or null</returns>
        public async Task<string> SendLink(string email)
        {
            email = Clean(email);
            if (!IsEmail(email))
                return BAD_EMAIL;

            string code;
            bool hasAccount;
            await _lock.WaitAsync();
            try
            {
                if (Settings.Mode == RegistrationMode.Closed || !ChecksEmail)
                    return "Load the page again: the settings were changed.";
                var now = DateTime.UtcNow;
                var recently = now.AddMinutes(-MINUTES_BETWEEN_LINKS);
                // They have one already
                if (_invitationRepository.Table.Any(x => x.Email == email && x.InvitedByUserId == null && x.CreatedOnUtc > recently))
                    return null;
                var hourAgo = now.AddHours(-1);
                if (_invitationRepository.Table.Count(x => x.InvitedByUserId == null && x.CreatedOnUtc > hourAgo) >= MAX_REGISTRATIONS)
                    return TOO_MANY;

                hasAccount = await _userService.GetUserByEmail(email) != null;
                code = await InsertInvitation(email, null, hasAccount ? now : now.AddHours(LINK_HOURS));
            }
            finally
            {
                _ = _lock.Release();
            }

            var error = hasAccount
                ? await _emailQueue.Add(QueuedEmailKind.Registration, $"You have an account at {_noteAppSettings.AppName}",
                    $"Someone, probably you, wanted to register with this address. There is already an account with it. Sign in at {Settings.Address}/login\n\nIf it wasn't you, you don't have to do anything.\n", email)
                : await _emailQueue.Add(QueuedEmailKind.Registration, $"Your account at {_noteAppSettings.AppName}",
                    $"Open this link to choose a password. It works for {LINK_HOURS} hours.\n\n{GetLink(Settings.Address, code)}\n\nIf you didn't register, you don't have to do anything.\n", email);
            if (error == null)
                return null;
            // So it can be tried again right away
            var hash = GetHash(code);
            await _invitationRepository.DeleteManyAsync(x => x.CodeHash == hash);
            return "The email couldn't be sent. Try it again later.";
        }

        #endregion

        #region Invitations

        private static string GetLink(string address, string code) => $"{address}/invitation/{code}";

        // Within the lock
        private async Task<string> InsertInvitation(string email, string userId, DateTime expiresOn)
        {
            var oldest = DateTime.UtcNow.AddDays(-KEEP_DAYS);
            await _invitationRepository.DeleteManyAsync(x => x.CreatedOnUtc < oldest);

            var code = RandomNumberGenerator.GetString(CHARACTERS, LENGTH);
            _ = await _invitationRepository.InsertAsync(new Invitation { CodeHash = GetHash(code), Email = email, InvitedByUserId = userId, ExpiresOnUtc = expiresOn });
            return code;
        }

        /// <summary>
        /// The ones that can still be used or were used, the last one first. Who manages accounts sees those of everyone.
        /// </summary>
        public IList<Invitation> GetInvitations(User user)
        {
            var now = DateTime.UtcNow;
            var seesAll = CanManageAccounts(user);
            return _invitationRepository.Table.Where(x => x.InvitedByUserId != null && (seesAll || x.InvitedByUserId == user.Id) && (x.UsedOnUtc != null || x.ExpiresOnUtc > now))
                .OrderByDescending(x => x.CreatedOnUtc).ToList();
        }

        /// <param name="address">Of the app, when it isn't in the settings</param>
        /// <returns>The link, whether it is emailed too, and what is wrong with one of them</returns>
        public async Task<(string Link, bool IsQueued, string Error)> Invite(User user, string email, string address)
        {
            email = Clean(email);
            if (!CanInvite(user))
                return (null, false, "You can't invite others.");
            if (!IsEmail(email))
                return (null, false, BAD_EMAIL);

            string code;
            await _lock.WaitAsync();
            try
            {
                if (await _userService.GetUserByEmail(email) != null)
                    return (null, false, EXISTS);
                var now = DateTime.UtcNow;
                var dayAgo = now.AddDays(-1);
                if (!CanManageAccounts(user) && _invitationRepository.Table.Count(x => x.InvitedByUserId == user.Id && x.CreatedOnUtc > dayAgo) >= MAX_INVITATIONS)
                    return (null, false, $"You can invite {MAX_INVITATIONS} people a day. Try it again tomorrow.");

                // Only the last link to someone works
                await _invitationRepository.UpdateManyAsync(x => x.InvitedByUserId == user.Id && x.Email == email && x.UsedOnUtc == null && x.ExpiresOnUtc > now,
                    UpdateBuilder<Invitation>.Create().Set(x => x.ExpiresOnUtc, now));
                code = await InsertInvitation(email, user.Id, now.AddDays(INVITATION_DAYS));
            }
            finally
            {
                _ = _lock.Release();
            }

            var link = GetLink(Settings.Address ?? address, code);
            if (!_emailSender.IsSetUp)
                return (link, false, null);
            var error = await _emailQueue.Add(QueuedEmailKind.Invitation, $"{user.Email} invites you to {_noteAppSettings.AppName}",
                $"{user.Email} invites you to try {_noteAppSettings.AppName}, an app for notes and tasks. What you write there is only for you.\n\n" +
                $"Open this link to choose a password. It works for {INVITATION_DAYS} days.\n\n{link}\n\nIf you don't want an account, you don't have to do anything.\n", email);
            return (link, error == null, error);
        }

        public async Task Cancel(User user, string id)
        {
            var now = DateTime.UtcNow;
            var seesAll = CanManageAccounts(user);
            await _invitationRepository.UpdateManyAsync(x => x.Id == id && x.InvitedByUserId != null && (seesAll || x.InvitedByUserId == user.Id) && x.UsedOnUtc == null && x.ExpiresOnUtc > now,
                UpdateBuilder<Invitation>.Create().Set(x => x.ExpiresOnUtc, now));
        }

        /// <returns>Null when the link doesn't work, or not anymore</returns>
        public async Task<Invitation> Find(string code)
        {
            var hash = GetHash(code);
            var now = DateTime.UtcNow;
            var invitation = _invitationRepository.Table.FirstOrDefault(x => x.CodeHash == hash && x.UsedOnUtc == null && x.ExpiresOnUtc > now);
            if (invitation == null)
                return null;
            // Not when that was taken away in the meantime
            var isAllowed = invitation.InvitedByUserId == null
                ? Settings.Mode != RegistrationMode.Closed
                : CanInvite(await _userService.GetUserById(invitation.InvitedByUserId));
            return isAllowed ? invitation : null;
        }

        /// <summary>
        /// Makes the account of a link. Who was invited doesn't need to be approved.
        /// </summary>
        public async Task<(User User, string Error)> Accept(string code, string password)
        {
            User user;
            await _lock.WaitAsync();
            try
            {
                var invitation = await Find(code);
                if (invitation == null)
                    return (null, "This link doesn't work anymore.");
                (user, var error) = await Insert(invitation.Email, password, isWaiting: invitation.InvitedByUserId == null && Settings.Mode == RegistrationMode.Approval);
                if (user == null)
                    return (null, error);
                await _invitationRepository.UpdateOneAsync(x => x.Id == invitation.Id,
                    UpdateBuilder<Invitation>.Create().Set(x => x.UsedOnUtc, DateTime.UtcNow).Set(x => x.UserId, user.Id));
            }
            finally
            {
                _ = _lock.Release();
            }
            await TellAdministrator(user);
            return (user, null);
        }

        #endregion
    }
}
