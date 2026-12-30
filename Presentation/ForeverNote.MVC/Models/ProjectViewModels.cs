using ForeverNote.Core.Domain.Notes;
using System.Text.RegularExpressions;
using ForeverNote.Core.Domain.Projects;
using ForeverNote.Services.Projects;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ForeverNote.MVC.Models
{
    /// <param name="Projects">Also the ones inside others, which come after the one that they are part of</param>
    public record ProjectsViewModel(IList<ProjectSummary> Projects, int LooseTaskCount);

    /// <param name="Inside">The projects inside it, at all levels</param>
    public record ProjectCardViewModel(ProjectSummary Summary, IList<ProjectSummary> Inside)
    {
        /// <param name="all">With the ones inside it</param>
        public static ProjectCardViewModel Create(ProjectSummary summary, IEnumerable<ProjectSummary> all) =>
            new(summary, all.Where(x => x != summary && x.Project.IsPartOf(summary.Project.Id)).ToList());
    }

    /// <param name="NotebookName">Null when there is none</param>
    /// <param name="Tasks">All of its own tasks</param>
    /// <param name="Inside">The projects inside it, at all levels</param>
    public record ProjectViewModel(ProjectSummary Summary, string? NotebookName, IList<ProjectTask> Tasks, IList<ProjectSummary> Inside);

    /// <param name="Parents">The projects that it can be part of</param>
    public record EditProjectViewModel(Project Project, bool IsNew, IList<SelectListItem> Notebooks, IList<Project> Parents);

    public record EditTaskViewModel(ProjectTask Task, IList<Project> Projects, TaskNotesViewModel Notes, IList<TaskCompletion> Completions);

    /// <param name="Hat">The one that is open</param>
    /// <param name="Task">The one that was drawn, or null</param>
    /// <param name="Resting">The first one that comes back is the first</param>
    /// <param name="Done">The one that was just done, or null</param>
    /// <param name="HasEarnedReward">By doing that one</param>
    public record HatViewModel(
        Hat Hat, IList<Hat> Hats, string Choices, int TaskCount, ProjectTask? Task, Project? Project, IList<Note> Notes, IList<ProjectTask> Resting, ProjectTask? Done, bool HasEarnedReward);

    public record EditHatViewModel(Hat Hat, bool IsNew, IList<Project> Projects);

    /// <param name="Result">Null when there is an error</param>
    /// <param name="IsCheck">Nothing was added yet</param>
    public record TaskImportViewModel(TaskImportResult? Result, bool IsCheck, string? Error = null);

    /// <param name="NotebookPaths">By notebook id</param>
    public record TaskNotesViewModel(IList<Note> Notes, IDictionary<string, string> NotebookPaths);

    /// <summary>The tasks that are linked to a note</summary>
    /// <param name="NewTaskIds">The ones that were just made, in the order of their lines</param>
    /// <param name="OpenTaskCount">For the menu, or null when it didn't change</param>
    public record NoteTasksOfProjectsViewModel(string NoteId, IList<string>? NewTaskIds = null, int? OpenTaskCount = null);

    /// <param name="Project">Null when it is shown already, or when there is none</param>
    public record TaskRowViewModel(ProjectTask Task, Project? Project = null);

    /// <param name="ProjectId">The project that the tasks go to, or null to choose one</param>
    /// <param name="IsDaily">For every day</param>
    /// <param name="IsReward">Treats</param>
    public record AddTasksViewModel(string? ProjectId, IList<Project>? Projects = null, bool IsDaily = false, bool IsReward = false);

    /// <param name="Tasks">Those for all days of the week</param>
    /// <param name="Today">Where the browser is</param>
    /// <param name="Projects">To choose from, for new tasks</param>
    public record DailyTasksViewModel(IList<TaskRowViewModel> Tasks, DateOnly Today, IList<Project> Projects)
    {
        public IList<TaskRowViewModel> TasksOfToday => Tasks.Where(x => TaskRepeat.IsOn(x.Task.Repeat, Today.DayOfWeek)).ToList();

        public IList<TaskRowViewModel> OtherTasks => Tasks.Except(TasksOfToday).ToList();
    }

    /// <param name="Projects">To choose from, for new tasks</param>
    public record TasksViewModel(IList<NoteTasksViewModel> Notes, IList<TaskRowViewModel> Tasks, IList<Project> Projects);

    /// <param name="Tasks">The ones that fit in this time, the best ones first</param>
    /// <param name="MoreCount">How many more fit</param>
    /// <param name="UnknownCount">Tasks that can be done now, but have no effort</param>
    public record TaskTimeViewModel(int Minutes, IList<TaskRowViewModel> Tasks, int MoreCount, int UnknownCount);

    public record TrashViewModel(NoteCardsViewModel Cards, IList<Project> Projects, IList<ProjectTask> Tasks);

    /// <summary>
    /// What the choices are called
    /// </summary>
    public static class TaskText
    {
        public static string Get(TaskEffort effort) => effort == TaskEffort.None ? "Unknown" : effort.ToString();

        public static string Get(TaskPriority priority) => priority.ToString();

        /// <summary>Like "XS (15 min)"</summary>
        public static string GetWithTime(TaskEffort effort) => TaskTime.GetMinutes(effort) is { } minutes ? $"{Get(effort)} ({GetTime(minutes)})" : Get(effort);

        /// <summary>Like "15 min" or "2 hours"</summary>
        public static string GetTime(int minutes) => minutes < 60 || minutes % 60 != 0 ? $"{minutes} min" : minutes == 60 ? "1 hour" : $"{minutes / 60} hours";

        public static string Get(ProjectStatus status) => status == ProjectStatus.OnHold ? "On hold" : status.ToString();

        /// <summary>Which tasks are in a hat, like "Priority Now, Next; effort XS"</summary>
        public static string Get(Hat hat, IList<Project> projects)
        {
            var parts = new List<string>();
            if (hat.Priorities.Count > 0)
                parts.Add("priority " + string.Join(", ", hat.Priorities.Select(x => Get((TaskPriority)x))));
            if (hat.Efforts.Count > 0)
                parts.Add("effort " + string.Join(", ", hat.Efforts.Select(x => Get((TaskEffort)x))));
            if (hat.IsToDo != null)
                parts.Add(hat.IsToDo.Value ? "to do" : "not marked to do");
            if (hat.IsReward != null)
                parts.Add(hat.IsReward.Value ? "rewards" : "no rewards");
            if (hat.IsRepeating != null)
                parts.Add(hat.IsRepeating.Value ? "repeating" : "not repeating");
            if (hat.ProjectIds.Count > 0)
            {
                var names = projects.Where(x => hat.ProjectIds.Contains(x.Id)).Select(x => x.PathName).ToList();
                if (hat.ProjectIds.Contains(""))
                    names.Add("no project");
                parts.Add(names.Count == 0 ? "projects that are gone" : string.Join(", ", names));
            }
            var text = string.Join("; ", parts);
            return text == "" ? "All tasks" : char.ToUpper(text[0]) + text[1..];
        }

        /// <summary>The addresses of web pages in a text</summary>
        public static IList<string> GetLinks(string? text) => Regex.Matches(text ?? "", @"https?://[^\s<>""]+", RegexOptions.IgnoreCase)
            .Select(x => TrimLink(x.Value))
            .Where(x => Uri.TryCreate(x, UriKind.Absolute, out _))
            .Distinct()
            .ToList();

        // What ends the sentence isn't part of it, but a bracket can be, like in ../Bridge_(card_game)
        private static string TrimLink(string link)
        {
            link = link.TrimEnd('.', ',', ';', ':', '!', '?', '\'');
            return link.EndsWith(')') && !link.Contains('(') ? TrimLink(link[..^1]) : link;
        }

        /// <summary>The class of its badge</summary>
        public static string GetColor(TaskPriority priority) => priority switch
        {
            TaskPriority.Urgent => "text-bg-danger",
            TaskPriority.Now => "text-bg-warning",
            TaskPriority.Next => "text-bg-primary",
            _ => "text-bg-secondary",
        };
    }
}
