using System.Collections.Generic;

namespace ForeverNote.Core.Domain.Projects
{
    /// <summary>
    /// A choice of tasks, to draw one of at random
    /// </summary>
    public class Hat : BaseEntity, IUserOwned
    {
        public string UserId { get; set; }

        public string Name { get; set; }

        private IList<string> _projectIds;

        /// <summary>With the projects inside them. Empty for all. An empty id stands for the tasks without a project.</summary>
        public IList<string> ProjectIds
        {
            get => _projectIds ??= [];
            set => _projectIds = value;
        }

        private IList<int> _priorities;

        /// <summary>See <see cref="TaskPriority"/>. Empty for all.</summary>
        public IList<int> Priorities
        {
            get => _priorities ??= [];
            set => _priorities = value;
        }

        private IList<int> _efforts;

        /// <summary>See <see cref="TaskEffort"/>. Empty for all.</summary>
        public IList<int> Efforts
        {
            get => _efforts ??= [];
            set => _efforts = value;
        }

        /// <summary>Only the ones that are marked, only the others, or null for both</summary>
        public bool? IsToDo { get; set; }

        public bool? IsReward { get; set; }

        public bool? IsRepeating { get; set; }

        /// <summary>The one that was drawn, or null. It can be done or changed since.</summary>
        public string TaskId { get; set; }

        private IList<string> _skippedTaskIds;

        /// <summary>They come back when the others were skipped too</summary>
        public IList<string> SkippedTaskIds
        {
            get => _skippedTaskIds ??= [];
            set => _skippedTaskIds = value;
        }
    }
}
