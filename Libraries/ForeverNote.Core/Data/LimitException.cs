using System;

namespace ForeverNote.Core.Data
{
    /// <summary>
    /// Someone has or uses more than their roles allow. The message is for them.
    /// </summary>
    public class LimitException : Exception
    {
        public LimitException(string message) : base(message)
        {
        }
    }
}
