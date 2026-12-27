using ForeverNote.Core.Domain.Users;
using Microsoft.AspNetCore.Identity;

namespace ForeverNote.Services.Users
{
    /// <summary>
    /// Hashes passwords with ASP.NET Core's own hasher. The salt is part of the hash.
    /// </summary>
    public static class UserPasswordHasher
    {
        private static readonly PasswordHasher<User> _hasher = new();
        private static readonly string _unknownUserHash = _hasher.HashPassword(null, "unknown user");

        /// <summary>
        /// Sets the hashed password on the user, without saving it
        /// </summary>
        public static void SetPassword(User user, string password)
        {
            user.Password = _hasher.HashPassword(user, password);
            user.PasswordFormat = PasswordFormat.Pbkdf2;
            user.PasswordSalt = null;
        }

        public static PasswordVerificationResult Verify(string hash, string password)
        {
            return string.IsNullOrEmpty(hash)
                ? PasswordVerificationResult.Failed
                : _hasher.VerifyHashedPassword(null, hash, password);
        }

        /// <summary>
        /// Takes as long as a real check, so the response time doesn't tell whether an account exists
        /// </summary>
        public static void VerifyUnknownUser(string password)
        {
            _ = _hasher.VerifyHashedPassword(null, _unknownUserHash, password);
        }
    }
}
