namespace ForeverNote.Core.Domain.Notes
{
    /// <summary>
    /// A sound that was recorded on the page of a note
    /// </summary>
    public class NoteRecording : BaseEntity, IUserOwned
    {
        public string UserId { get; set; }

        public string NoteId { get; set; }

        public string Title { get; set; }

        public string MimeType { get; set; }

        /// <summary>
        /// Measured by the page, because browsers don't put it in the file
        /// </summary>
        public int DurationSeconds { get; set; }

        /// <summary>
        /// In bytes. Null when it is from before this was stored, and not measured yet: see ContentStore.MeasureSizes.
        /// </summary>
        public long? Size { get; set; }

        /// <summary>
        /// Can be large, so lists of recordings leave it out
        /// </summary>
        public byte[] Content { get; set; }
    }
}
