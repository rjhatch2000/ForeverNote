using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Common;
using ForeverNote.Core.Domain.Messages;
using ForeverNote.Core.Domain.Users;
using ForeverNote.Services.Alerts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ForeverNote.Services.Users
{
    /// <summary>
    /// Emails links to choose a new password with. Each is for one account: its row in password_resets has the user from the
    /// start. A code from the file of the app only gets one when it is used.
    /// </summary>
    public class PasswordResetLinks
    {
        public const int MINUTES = 60;

        // For each account, so nobody can fill the mailbox of someone else
        private const int MINUTES_BETWEEN = 5;
        private const int MAX_IN_DAY = 10;
        private const string CHARACTERS = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
        private const int LENGTH = 43;

        private static readonly SemaphoreSlim _lock = new(1, 1);

        private readonly IRepository<PasswordReset> _passwordResetRepository;
        private readonly IUserService _userService;
        private readonly IUserManagerService _userManagerService;
        private readonly AccountRegistration _registration;
        private readonly EmailQueue _emailQueue;
        private readonly NoteAppSettings _noteAppSettings;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<PasswordResetLinks> _logger;

        public PasswordResetLinks(IRepository<PasswordReset> passwordResetRepository, IUserService userService, IUserManagerService userManagerService,
            AccountRegistration registration, EmailQueue emailQueue, NoteAppSettings noteAppSettings, IServiceScopeFactory scopeFactory, ILogger<PasswordResetLinks> logger)
        {
            _passwordResetRepository = passwordResetRepository;
            _userService = userService;
            _userManagerService = userManagerService;
            _registration = registration;
            _emailQueue = emailQueue;
            _noteAppSettings = noteAppSettings;
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        /// <summary>
        /// Whether the app can send them: it needs an email account, and its own address
        /// </summary>
        public bool IsAvailable => _registration.ChecksEmail;

        /// <summary>
        /// Emails a link when there is an account with this address. It doesn't wait for that: how long it takes would tell
        /// whether there is one.
        /// </summary>
        public void SendInBackground(string email)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    // The one of the request ends before this does
                    await using var scope = _scopeFactory.CreateAsyncScope();
                    var links = scope.ServiceProvider.GetRequiredService<PasswordResetLinks>();
                    if (await scope.ServiceProvider.GetRequiredService<IUserService>().GetUserByEmail(email.Trim()) is { } user)
                        _ = await links.Send(user);
                }
                catch (Exception exception)
                {
                    _logger.LogError(exception, "Could not email a link for a new password");
                }
            });
        }

        /// <summary>
        /// Emails a link to the address of the account. Nobody else sees it, also not who asked for it.
        /// </summary>
        /// <returns>What is wrong, or null when it will be sent</returns>
        public async Task<string> Send(User user)
        {
            if (!IsAvailable)
                return "Email isn't set up.";
            if (user is not { Active: true, Deleted: false, IsSystemAccount: false })
                return "This account can't sign in.";

            var code = RandomNumberGenerator.GetString(CHARACTERS, LENGTH);
            var hash = GetHash(code);
            await _lock.WaitAsync();
            try
            {
                var now = DateTime.UtcNow;
                var (recently, dayAgo) = (now.AddMinutes(-MINUTES_BETWEEN), now.AddDays(-1));
                if (_passwordResetRepository.Table.Any(x => x.UserId == user.Id && x.UsedOnUtc == null && x.CreatedOnUtc > recently)
                    || _passwordResetRepository.Table.Count(x => x.UserId == user.Id && x.CreatedOnUtc > dayAgo) >= MAX_IN_DAY)
                {
                    return "It got a link already. Try it again later.";
                }
                _ = await _passwordResetRepository.InsertAsync(new PasswordReset { CodeHash = hash, UserId = user.Id, ExpiresOnUtc = now.AddMinutes(MINUTES) });
            }
            finally
            {
                _ = _lock.Release();
            }

            var error = await _emailQueue.Add(QueuedEmailKind.PasswordReset, $"A new password for {_noteAppSettings.AppName}",
                $"Open this link to choose a new password. It works once, for {MINUTES} minutes.\n\n{_registration.Settings.Address}/reset-password/{code}\n\n" +
                "If you didn't ask for it, you don't have to do anything. Your password stays the same.\n", user.Email, user.Id, maxDelay: TimeSpan.FromMinutes(MINUTES));
            if (error != null)
            {
                _logger.LogError("Could not email a link for a new password: {Error}", error);
                // So it can be tried again right away
                await _passwordResetRepository.DeleteManyAsync(x => x.CodeHash == hash);
                return "The email couldn't be sent.";
            }
            return null;
        }

        /// <returns>The account that the link is for, or null when it doesn't work, or not anymore</returns>
        public async Task<User> Find(string code)
        {
            var hash = GetHash(code);
            var now = DateTime.UtcNow;
            var reset = _passwordResetRepository.Table.FirstOrDefault(x => x.CodeHash == hash && x.UserId != null && x.UsedOnUtc == null && x.ExpiresOnUtc > now);
            if (reset == null)
                return null;
            // Every new password ends the links from before it, however it was chosen
            return await _userService.GetUserById(reset.UserId) is { Active: true, Deleted: false } user && !(user.PasswordChangeDateUtc >= reset.CreatedOnUtc) ? user : null;
        }

        /// <summary>
        /// Changes the password. That also ends all logins.
        /// </summary>
        /// <returns>What is wrong, or null when it is changed</returns>
        public async Task<string> Use(string code, string password)
        {
            if (_registration.GetPasswordError(password) is { } error)
                return error;

            await _lock.WaitAsync();
            try
            {
                var user = await Find(code);
                if (user == null)
                    return "This link doesn't work anymore.";
                var hash = GetHash(code);
                await _passwordResetRepository.UpdateManyAsync(x => x.CodeHash == hash, UpdateBuilder<PasswordReset>.Create().Set(x => x.UsedOnUtc, DateTime.UtcNow));
                await _userManagerService.ChangePassword(new ChangePasswordRequest(user.Email, password));

                // Wrong passwords may have blocked the login
                user = await _userService.GetUserById(user.Id);
                user.FailedLoginAttempts = 0;
                user.CannotLoginUntilDateUtc = null;
                await _userService.UpdateUserLastLoginDate(user);
                return null;
            }
            finally
            {
                _ = _lock.Release();
            }
        }

        private static string GetHash(string code) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code ?? "")));
    }
}
