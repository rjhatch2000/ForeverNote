namespace ForeverNote.Core.Domain.Notes
{
    /// <summary>
    /// A file that was added to a note, of any type
    /// </summary>
    public class NoteFile : BaseEntity, IUserOwned
    {
        public string UserId { get; set; }

        public string NoteId { get; set; }

        /// <summary>
        /// With its extension, which says what can be done with it. See NoteFileType.
        /// </summary>
        public string Name { get; set; }

        public long Size { get; set; }

        /// <summary>
        /// Can be large, so lists of files leave it out
        /// </summary>
        public byte[] Content { get; set; }
    }
}
