namespace ForeverNote.Core.Domain.Users 
{ 
    public enum PasswordFormat
    {
        Clear = 0,
        Hashed = 1,
        Encrypted = 2,
        /// <summary>
        /// ASP.NET Core's password hasher (salted and deliberately slow). All new passwords use it;
        /// the other formats are only read, and are converted at the next login.
        /// </summary>
        Pbkdf2 = 3
    }
}
