using System;
using System.Collections.Generic;

namespace ForeverNote.Core.Domain.Projects
{
    /// <summary>
    /// How soon. The numbers are stored; <see cref="Rank"/> gives the order.
    /// </summary>
    public enum TaskPriority
    {
        None = 0,
        Urgent = 1,
        Now = 2,
        Next = 3,
        Soon = 4,
        Backlog = 5,
        Deferred = 6,
    }

    /// <summary>
    /// How much work, in the sizes of shirts
    /// </summary>
    public enum TaskEffort
    {
        None = 0,
        XXS = 1,
        XS = 2,
        S = 3,
        M = 4,
        L = 5,
        XL = 6,
        XXL = 7,
    }

    /// <summary>
    /// Something to do. Not to be confused with an item of a checklist, which is only text in a note, or a ScheduleTask.
    /// </summary>
    public class ProjectTask : BaseEntity, IUserOwned, ITrashable
    {
        public string UserId { get; set; }

        /// <summary>Empty when it isn't in a project</summary>
        public string ProjectId { get; set; }

        public string Title { get; set; }

        public string Description { get; set; }

        public TaskEffort Effort { get; set; }

        public TaskPriority Priority { get; set; }

        /// <summary>Picked to be done in the near future</summary>
        public bool IsToDo { get; set; }

        /// <summary>When someone began with it, or null. Not anymore when it is done.</summary>
        public DateTime? StartedOnUtc { get; set; }

        /// <summary>Someone or something else has to come first</summary>
        public bool IsWaitingOn { get; set; }

        /// <summary>Who or what it waits on, or null when that isn't known</summary>
        public string WaitingFor { get; set; }

        public DateTime? WaitingSinceUtc { get; set; }

        /// <summary>A treat</summary>
        public bool IsReward { get; set; }

        public DateOnly? DueOn { get; set; }

        private IList<string> _noteIds;

        /// <summary>The notes that it came from or that explain it. Those can be in the trash, or gone.</summary>
        public IList<string> NoteIds
        {
            get => _noteIds ??= [];
            set => _noteIds = value;
        }

        private IList<string> _tags;

        /// <summary>Besides the ones of its project</summary>
        public IList<string> Tags
        {
            get => _tags ??= [];
            set => _tags = value;
        }

        /// <summary>Null when it isn't done</summary>
        public DateTime? CompletedOnUtc { get; set; }

        /// <summary>How long it rests after it was done, like 1w, before it has to be done again, or the days of a daily task. See TaskRepeat. Null for once.</summary>
        public string Repeat { get; set; }

        /// <summary>The place of a daily task in its list, from 1. The ones with 0 come last.</summary>
        public int DailyOrder { get; set; }

        /// <summary>When a repeating task that is done has to be done again. It isn't done anymore from then on.</summary>
        public DateTime? ReadyOnUtc { get; set; }

        /// <summary>In the trash by itself. When only its project is, this is false.</summary>
        public bool IsDeleted { get; set; }

        /// <inheritdoc cref="ITrashable.DeletedOnUtc"/>
        public DateTime? DeletedOnUtc { get; set; }
    }
}
