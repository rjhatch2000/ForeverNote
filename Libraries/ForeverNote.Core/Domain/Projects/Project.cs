using System.Collections.Generic;

namespace ForeverNote.Core.Domain.Projects
{
    public enum ProjectStatus
    {
        Active = 0,
        /// <summary>Its tasks are only on its own page</summary>
        OnHold = 1,
        /// <summary>Like on hold, but it isn't expected back</summary>
        Finished = 2,
    }

    /// <summary>
    /// Things to do that belong together. Ideas and reference go in a notebook, which a project can point to.
    /// </summary>
    public class Project : BaseEntity
    {
        public string Name { get; set; }

        public string Description { get; set; }

        public ProjectStatus Status { get; set; }

        /// <summary>It has no end, so how far it is says nothing</summary>
        public bool IsOngoing { get; set; }

        public TaskPriority Priority { get; set; }

        /// <summary>Its tasks are treats</summary>
        public bool IsReward { get; set; }

        /// <summary>The notebook with its background, or empty. That notebook can be gone.</summary>
        public string NotebookId { get; set; }

        private IList<string> _tags;

        /// <summary>All of its tasks have them too</summary>
        public IList<string> Tags
        {
            get => _tags ??= [];
            set => _tags = value;
        }

        /// <summary>In the trash, with its tasks</summary>
        public bool IsDeleted { get; set; }
    }
}
