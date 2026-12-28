using ForeverNote.Core.Configuration;

namespace ForeverNote.Core.Domain.Common
{
    public enum EmailSecurity
    {
        StartTls = 0,
        Ssl = 1,
        None = 2,
    }

    /// <summary>
    /// The account that the app sends its emails with
    /// </summary>
    public class EmailSettings : ISettings
    {
        /// <summary>Null when email isn't set up</summary>
        public string Host { get; set; }
        public int Port { get; set; } = 587;
        public EmailSecurity Security { get; set; }
        public string UserName { get; set; }
        /// <summary>Encrypted with the keys in App_Data, which aren't in the backups</summary>
        public string ProtectedPassword { get; set; }
        public string From { get; set; }
        public string To { get; set; }
    }
}
