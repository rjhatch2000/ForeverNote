using ForeverNote.Core.Domain.Projects;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ForeverNote.Services.Projects
{
    /// <summary>
    /// The columns of the board
    /// </summary>
    public enum TaskStage
    {
        /// <summary>Not picked to be done soon</summary>
        Later,
        ToDo,
        Doing,
        Waiting,
        Done,
    }

    public record TaskBoardColumn(TaskStage Stage, IList<ProjectTask> Tasks);

    /// <summary>
    /// Tasks in columns, by how far they are. That isn't stored by itself: it follows from what the other pages show too.
    /// </summary>
    public class TaskBoard
    {
        /// <summary>Stands for the tasks without a project</summary>
        public const string NO_PROJECT = "none";

        /// <summary>How long a task stays on the board after it was done</summary>
        public const int DONE_DAYS = 7;

        private readonly Dictionary<string, Project> _projects;

        /// <param name="tasks">All tasks</param>
        /// <param name="projects">All projects</param>
        /// <param name="projectIds">Only the tasks of one of these and the projects inside them, or of all active projects when it is empty. Ids of projects that are gone are ignored.</param>
        /// <param name="tags">Only the tasks with one of these, or all when it is empty. Tags that are gone are ignored.</param>
        public TaskBoard(IList<ProjectTask> tasks, IList<Project> projects, IEnumerable<string> projectIds, IEnumerable<string> tags)
        {
            _projects = projects.ToDictionary(x => x.Id);
            ProjectIds = projectIds.Where(x => x == NO_PROJECT || _projects.ContainsKey(x)).Distinct().ToList();
            var tagsInUse = projects.SelectMany(x => x.Tags).Concat(tasks.SelectMany(x => x.Tags)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            Tags = tags.Where(tagsInUse.Contains).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            var since = DateTime.UtcNow.AddDays(-DONE_DAYS);
            // The daily tasks have their own list
            All = tasks.Where(x => !TaskRepeat.IsDaily(x.Repeat) && (x.CompletedOnUtc == null || x.CompletedOnUtc >= since)).ToList();
            var found = All
                .Where(x => ProjectIds.Count > 0 ? IsChosen(x) : IsActive(x))
                .Where(x => Tags.Count == 0 || GetTags(x).Any(tag => Tags.Contains(tag, StringComparer.OrdinalIgnoreCase)))
                .ToLookup(GetStage);
            Columns = Enum.GetValues<TaskStage>().Select(stage => new TaskBoardColumn(stage, (stage == TaskStage.Done
                ? found[stage].OrderByDescending(x => x.CompletedOnUtc)
                : ProjectService.Sort(found[stage]).OrderBy(x => ProjectService.Rank(GetPriority(x)))).ToList())).ToList();
        }

        /// <summary>The projects that were chosen and exist</summary>
        public IList<string> ProjectIds { get; }

        /// <summary>The tags that were chosen and exist</summary>
        public IList<string> Tags { get; }

        /// <summary>What can be on the board, whatever is chosen</summary>
        public IList<ProjectTask> All { get; }

        public IList<TaskBoardColumn> Columns { get; }

        /// <returns>Null when it has none</returns>
        public Project GetProject(ProjectTask task) => _projects.GetValueOrDefault(task.ProjectId ?? "");

        /// <summary>Not in a project that is on hold or finished</summary>
        public bool IsActive(ProjectTask task) => GetProject(task)?.IsActive != false;

        public bool IsActive(string projectId) => _projects.GetValueOrDefault(projectId)?.IsActive == true;

        /// <summary>In one of the projects that were chosen, or in one inside them that isn't on hold or finished</summary>
        public bool IsChosen(ProjectTask task) => IsChosen(GetProject(task)?.Id ?? NO_PROJECT);

        /// <param name="projectId">Or <see cref="NO_PROJECT"/></param>
        public bool IsChosen(string projectId) => projectId == NO_PROJECT ? ProjectIds.Contains(NO_PROJECT) : _projects.GetValueOrDefault(projectId) is { } project && ProjectIds.Any(project.IsActiveIn);

        public TaskPriority GetPriority(ProjectTask task) => ProjectService.GetPriority(task, GetProject(task));

        /// <summary>Also those of its project, and of the ones that project is part of</summary>
        public IEnumerable<string> GetTags(ProjectTask task) => task.Tags.Concat(GetProject(task)?.PathTags ?? []).Distinct(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Changes a task that isn't done without saving it
        /// </summary>
        /// <param name="stage">For <see cref="TaskStage.Done"/>, also see <see cref="ProjectService.SetDone"/></param>
        public static void SetStage(ProjectTask task, TaskStage stage)
        {
            ProjectService.SetWaiting(task, stage == TaskStage.Waiting, task.WaitingFor);
            // One that waits, or that comes back after it was done, is still picked
            if (stage is TaskStage.Later or TaskStage.ToDo or TaskStage.Doing)
            {
                task.IsToDo = stage != TaskStage.Later;
                task.StartedOnUtc = stage == TaskStage.Doing ? task.StartedOnUtc ?? DateTime.UtcNow : null;
            }
        }

        public static TaskStage GetStage(ProjectTask task)
        {
            return task.CompletedOnUtc != null ? TaskStage.Done
                : task.IsWaitingOn ? TaskStage.Waiting
                : task.StartedOnUtc != null ? TaskStage.Doing
                : task.IsToDo ? TaskStage.ToDo
                : TaskStage.Later;
        }
    }
}
