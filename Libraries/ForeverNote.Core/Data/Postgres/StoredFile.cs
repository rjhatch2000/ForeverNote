using System;

namespace ForeverNote.Core.Data.Postgres
{
    /// <summary>
    /// Content of an uploaded file
    /// </summary>
    public class StoredFile
    {
        public string Id { get; set; } = UniqueIdentifier.New;
        public string Filename { get; set; }
        public byte[] Content { get; set; }
        public DateTime CreatedOnUtc { get; set; } = DateTime.UtcNow;
    }
}
