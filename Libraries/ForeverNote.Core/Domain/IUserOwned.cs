namespace ForeverNote.Core.Domain
{
    /// <summary>
    /// Something that belongs to one user. The others can't see or change it: ForeverNoteDbContext takes care of that,
    /// for every query and every change.
    /// </summary>
    public interface IUserOwned
    {
        /// <summary>
        /// The owner. ForeverNoteDbContext fills it in, and never changes it after that.
        /// </summary>
        string UserId { get; set; }
    }
}
