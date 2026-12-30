using System;

namespace ForeverNote.Core.Domain.Projects
{
    /// <summary>
    /// A time that a repeating task was done. The task itself only knows the last one, until it has to be done again.
    /// </summary>
    public class TaskCompletion : BaseEntity, IUserOwned
    {
        public string UserId { get; set; }

        public string TaskId { get; set; }

        public DateTime DoneOnUtc { get; set; }

        /// <summary>The date and repeat that the task had, in case it wasn't done after all</summary>
        public DateOnly? DueOn { get; set; }

        public string Repeat { get; set; }
    }
}
