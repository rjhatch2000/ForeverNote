using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Users;
using ForeverNote.Core.Extensions;
using System.Security.Cryptography;
using System.Text;

namespace ForeverNote.MVC.Factories
{
    /// <summary>
    /// A code to choose a new password without the old one. For when the app can't email a link, it writes the code to a file.
    /// Only someone who can open the files of the app can read it, and that person can get at the notes anyway.
    /// The password_resets table has a hash of the code, and shows when codes were made and used. Rows that have a user before
    /// they are used belong to an emailed link, see <see cref="ForeverNote.Services.Users.PasswordResetLinks"/>.
    /// </summary>
    public class PasswordResetCode
    {
        public const string FILE_NAME = "PasswordReset.txt";
        public const int MINUTES = 15;

        // Without characters that look the same. Twelve of these can't be guessed in the time that a code works.
        private const string CHARACTERS = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        private const int LENGTH = 12;
        private const string CODE_LINE = "Code:";
        private const int KEEP_DAYS = 365;

        private static readonly SemaphoreSlim _lock = new(1, 1);

        private readonly IRepository<PasswordReset> _passwordResetRepository;
        private readonly ILogger<PasswordResetCode> _logger;

        public PasswordResetCode(IRepository<PasswordReset> passwordResetRepository, ILogger<PasswordResetCode> logger)
        {
            _passwordResetRepository = passwordResetRepository;
            _logger = logger;
        }

        // Outside of wwwroot, so nobody can download it
        private static string FilePath => Path.Combine(CommonPath.BaseDirectory, CommonPath.AppData, CommonPath.Param, FILE_NAME);

        /// <summary>
        /// Writes a code to the file, unless the file has one that still works: anyone can ask for a code, and that
        /// shouldn't end the one that is being used.
        /// </summary>
        /// <param name="emails">The accounts it can be used for</param>
        public async Task Create(IEnumerable<string> emails)
        {
            await _lock.WaitAsync();
            try
            {
                if (File.Exists(FilePath))
                {
                    var line = (await File.ReadAllLinesAsync(FilePath)).FirstOrDefault(x => x.StartsWith(CODE_LINE));
                    if (Find(line?[CODE_LINE.Length..]) != null)
                        return;
                }

                // One code works at a time
                var now = DateTime.UtcNow;
                await _passwordResetRepository.UpdateManyAsync(x => x.UserId == null && x.UsedOnUtc == null && x.ExpiresOnUtc > now,
                    UpdateBuilder<PasswordReset>.Create().Set(x => x.ExpiresOnUtc, now));
                var oldest = now.AddDays(-KEEP_DAYS);
                await _passwordResetRepository.DeleteManyAsync(x => x.ExpiresOnUtc < oldest);

                var code = RandomNumberGenerator.GetString(CHARACTERS, LENGTH);
                var reset = await _passwordResetRepository.InsertAsync(new PasswordReset
                {
                    CodeHash = GetHash(code),
                    ExpiresOnUtc = now.AddMinutes(MINUTES),
                });

                await File.WriteAllLinesAsync(FilePath,
                [
                    "Someone asked for a new ForeverNote password on the login page.",
                    "If that wasn't you, you can delete this file.",
                    "",
                    $"{CODE_LINE}  {string.Join('-', code.Chunk(4).Select(x => new string(x)))}",
                    $"Email: {string.Join(", ", emails)}",
                    "",
                    $"The code works once, until {reset.ExpiresOnUtc.ToLocalTime():HH:mm}.",
                ]);
                _logger.LogWarning("Someone asked for a new password. The code is in {File}", FilePath);
            }
            finally
            {
                _ = _lock.Release();
            }
        }

        public bool IsValid(string code) => Find(code) != null;

        /// <returns>False when it isn't valid, or was used just before</returns>
        public async Task<bool> TryUse(string code, string userId)
        {
            await _lock.WaitAsync();
            try
            {
                var reset = Find(code);
                if (reset == null)
                    return false;

                reset.UsedOnUtc = DateTime.UtcNow;
                reset.UserId = userId;
                _ = await _passwordResetRepository.UpdateAsync(reset);

                try
                {
                    File.Delete(FilePath);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // The code in it doesn't work anymore
                    _logger.LogWarning(exception, "Could not delete {File}", FilePath);
                }
                return true;
            }
            finally
            {
                _ = _lock.Release();
            }
        }

        // Null when the code is wrong, used or too old
        private PasswordReset? Find(string? code)
        {
            code = string.Concat((code ?? "").Where(char.IsAsciiLetterOrDigit)).ToUpperInvariant();
            var hash = GetHash(code);
            var now = DateTime.UtcNow;
            return _passwordResetRepository.Table.FirstOrDefault(x => x.CodeHash == hash && x.UserId == null && x.UsedOnUtc == null && x.ExpiresOnUtc > now);
        }

        // Not slow like the hash of a password: the code is random, and doesn't work for long
        private static string GetHash(string code) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));
    }
}
