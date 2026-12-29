using ForeverNote.Core.Domain.Projects;
using ForeverNote.Services.Projects;

namespace ForeverNote.MVC.Models
{
    public enum TaskGridState { Open, Done, All }

    public enum TaskGridKind { All, ToDo, Waiting, Reward, Repeating, Daily, Dated }

    public enum TaskGridSort { Project, Title, Priority, Effort, Due }

    /// <summary>
    /// Which tasks are in the grid, and in which order. It is in the address of the page.
    /// </summary>
    public class TaskGridFilter
    {
        public const string NO_PROJECT = "none";

        /// <summary>Words that are all in the title, the description or a tag</summary>
        public string? Text { get; set; }

        /// <summary>The id of a project, <see cref="NO_PROJECT"/>, or empty for all</summary>
        public string? Project { get; set; }

        public TaskGridState State { get; set; }

        public TaskPriority? Priority { get; set; }

        public TaskEffort? Effort { get; set; }

        public TaskGridKind Kind { get; set; }

        public TaskGridSort Sort { get; set; }

        public bool IsDescending { get; set; }

        public IList<ProjectTask> Apply(IEnumerable<ProjectTask> tasks, IList<Project> projects)
        {
            var words = (Text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            // With the projects inside it
            var projectIds = projects.Where(x => x.IsPartOf(Project ?? "")).Select(x => x.Id).ToHashSet();
            var found = ProjectService.Sort(tasks.Where(x =>
                words.All(word => Contains(x.Title, word) || Contains(x.Description, word) || x.Tags.Any(tag => Contains(tag, word))) &&
                (string.IsNullOrEmpty(Project) || (Project == NO_PROJECT ? string.IsNullOrEmpty(x.ProjectId) : projectIds.Contains(x.ProjectId ?? ""))) &&
                (State == TaskGridState.All || (State == TaskGridState.Done) == (x.CompletedOnUtc != null)) &&
                (Priority == null || x.Priority == Priority) &&
                (Effort == null || x.Effort == Effort) &&
                Kind switch
                {
                    TaskGridKind.ToDo => x.IsToDo,
                    TaskGridKind.Waiting => x.IsWaitingOn,
                    TaskGridKind.Reward => x.IsReward,
                    TaskGridKind.Repeating => x.Repeat != null && !TaskRepeat.IsDaily(x.Repeat),
                    TaskGridKind.Daily => TaskRepeat.IsDaily(x.Repeat),
                    TaskGridKind.Dated => x.DueOn != null,
                    _ => true,
                }));

            // The ones without a value are last, in both directions
            var places = projects.Select((x, i) => (x.Id, i)).ToDictionary(x => x.Id, x => x.i);
            return (Sort switch
            {
                TaskGridSort.Title => Order(found, x => true, x => x.Title, StringComparer.CurrentCultureIgnoreCase),
                TaskGridSort.Priority => Order(found, x => x.Priority != 0, x => ProjectService.Rank(x.Priority)),
                TaskGridSort.Effort => Order(found, x => x.Effort != 0, x => x.Effort),
                TaskGridSort.Due => Order(found, x => x.DueOn != null, x => x.DueOn),
                _ => Order(found, x => places.ContainsKey(x.ProjectId ?? ""), x => places.GetValueOrDefault(x.ProjectId ?? "")),
            }).ToList();
        }

        private IEnumerable<ProjectTask> Order<T>(IEnumerable<ProjectTask> tasks, Func<ProjectTask, bool> hasValue, Func<ProjectTask, T> getValue, IComparer<T>? comparer = null)
        {
            var ordered = tasks.OrderByDescending(hasValue);
            return IsDescending ? ordered.ThenByDescending(getValue, comparer) : ordered.ThenBy(getValue, comparer);
        }

        private static bool Contains(string? text, string word) => text?.Contains(word, StringComparison.CurrentCultureIgnoreCase) == true;
    }

    /// <param name="Ids">Of all tasks that were found, in their order</param>
    /// <param name="Rows">The first ones</param>
    public record TaskGridViewModel(TaskGridFilter Filter, IList<string> Ids, TaskGridRowsViewModel Rows);

    /// <param name="Message">What was changed, or null</param>
    /// <param name="OpenTaskCount">For the menu, or null when nothing changed</param>
    public record TaskGridRowsViewModel(IList<ProjectTask> Tasks, IList<Project> Projects, string? Message = null, string? UndoId = null, int? OpenTaskCount = null);
}
