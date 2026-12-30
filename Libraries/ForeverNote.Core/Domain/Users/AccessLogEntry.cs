namespace ForeverNote.Core.Domain.Users
{
    /// <summary>
    /// Something that was done with a <see cref="Permission"/>. A trigger in the database refuses to change or delete these.
    /// </summary>
    public class AccessLogEntry : BaseEntity
    {
        /// <summary>Who did it</summary>
        public string UserId { get; set; }

        /// <summary>At that moment</summary>
        public string UserEmail { get; set; }

        /// <summary>Like "Switched off the account"</summary>
        public string Action { get; set; }

        /// <summary>The email of an account, or the name of something else. Can be null.</summary>
        public string About { get; set; }

        /// <summary>The account that it is about, or null</summary>
        public string AboutUserId { get; set; }

        public string Details { get; set; }
    }
}
