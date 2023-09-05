using System;

namespace ForeverNote.Core.Domain
{
    public class NotFoundException : Exception
    {
        public NotFoundException() : base() { }

        public NotFoundException(string message) : base($"{message} Record Not Found") { }
    }
}
