using ForeverNote.Core.Domain.Notebooks;
using ForeverNote.Core.Domain.Projects;

namespace ForeverNote.MVC.Models
{
    /// <summary>
    /// The weekly review
    /// </summary>
    public class ReviewViewModel
    {
        /// <summary>Null when this is the first one</summary>
        public required DateTime? LastReview { get; init; }

        /// <summary>Since the last review, or in the last week. With how many times.</summary>
        public required IList<(ProjectTask Task, int Count)> Done { get; init; }

        /// <summary>Null when there is none</summary>
        public required Notebook? Inbox { get; init; }

        public required int InboxNoteCount { get; init; }

        /// <summary>Tasks and unchecked items that are late or due in the next days</summary>
        public required TasksViewModel Dated { get; init; }

        public required IList<TaskRowViewModel> Waiting { get; init; }

        /// <summary>Active ones, where nothing can be done</summary>
        public required IList<(Project Project, string Reason)> StuckProjects { get; init; }

        public required IList<Project> ProjectsOnHold { get; init; }

        /// <summary>Tasks that nobody changed or looked at for a long time, the oldest ones first</summary>
        public required IList<TaskRowViewModel> Old { get; init; }

        public required int MoreOldCount { get; init; }

        /// <summary>As many as the grid shows</summary>
        public required int NoPriorityCount { get; init; }

        public required int NoEffortCount { get; init; }
    }
}
