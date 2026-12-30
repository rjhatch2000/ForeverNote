using System;
using System.Collections.Generic;
using System.Linq;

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
    public class Project : BaseEntity, IUserOwned, ITrashable
    {
        public string UserId { get; set; }

        public string Name { get; set; }

        /// <summary>The project that it is part of, or empty at the top level. That project can be gone.</summary>
        public string ParentId { get; set; }

        /// <summary>Isn't stored: whoever reads the projects links them. Null at the top level.</summary>
        public Project Parent { get; set; }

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

        /// <summary>Whether the menu shows the projects inside it</summary>
        public bool NavigationExpanded { get; set; }

        /// <summary>In the trash, with its tasks and the projects inside it. Those aren't marked themselves.</summary>
        public bool IsDeleted { get; set; }

        /// <inheritdoc cref="ITrashable.DeletedOnUtc"/>
        public DateTime? DeletedOnUtc { get; set; }

        #region With the projects that it is part of

        /// <summary>
        /// The projects that it is part of, from the top level down, and itself as the last one
        /// </summary>
        public IList<Project> GetPath()
        {
            var path = new List<Project>();
            for (var project = this; project != null; project = project.Parent)
                path.Insert(0, project);
            return path;
        }

        /// <summary>Like "House / Bedroom"</summary>
        public string PathName => string.Join(" / ", GetPath().Select(x => x.Name));

        /// <summary>What is inside a project that is on hold or finished, is that too</summary>
        public ProjectStatus PathStatus => GetPath().Max(x => x.Status);

        public bool IsActive => PathStatus == ProjectStatus.Active;

        public bool IsInTrash => GetPath().Any(x => x.IsDeleted);

        /// <summary>Its own, or else that of the nearest project around it that has one</summary>
        public TaskPriority PathPriority => GetPath().LastOrDefault(x => x.Priority != TaskPriority.None)?.Priority ?? TaskPriority.None;

        public bool IsInReward => GetPath().Any(x => x.IsReward);

        /// <summary>Its own, and those of the projects that it is part of</summary>
        public IEnumerable<string> PathTags => GetPath().Reverse().SelectMany(x => x.Tags).Distinct(StringComparer.OrdinalIgnoreCase);

        /// <summary>Whether it is this project, or somewhere inside it</summary>
        public bool IsPartOf(string projectId) => GetPath().Any(x => x.Id == projectId);

        /// <summary>
        /// Like <see cref="IsPartOf"/>, but not when it is on hold or finished while that project itself isn't
        /// </summary>
        public bool IsActiveIn(string projectId)
        {
            var path = GetPath().SkipWhile(x => x.Id != projectId).ToList();
            return path.Count > 0 && path.Skip(1).All(x => x.Status == ProjectStatus.Active);
        }

        #endregion
    }
}
