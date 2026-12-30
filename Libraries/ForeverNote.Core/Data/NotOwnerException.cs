using System;

namespace ForeverNote.Core.Data
{
    /// <summary>
    /// Someone tried to change something of another user
    /// </summary>
    public class NotOwnerException : Exception
    {
        public NotOwnerException(Exception innerException = null) : base("This belongs to another user.", innerException)
        {
        }
    }
}
