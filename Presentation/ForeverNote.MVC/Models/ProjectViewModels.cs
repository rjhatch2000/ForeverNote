using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Domain.Projects;
using ForeverNote.Services.Projects;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ForeverNote.MVC.Models
{
    public record ProjectsViewModel(IList<ProjectSummary> Projects, int LooseTaskCount);

    /// <param name="NotebookName">Null when there is none</param>
    /// <param name="Tasks">All of its tasks</param>
    public record ProjectViewModel(ProjectSummary Summary, string? NotebookName, IList<ProjectTask> Tasks);

    public record EditProjectViewModel(Project Project, bool IsNew, IList<SelectListItem> Notebooks);

    public record EditTaskViewModel(ProjectTask Task, IList<Project> Projects, TaskNotesViewModel Notes);

    /// <param name="NotebookPaths">By notebook id</param>
    public record TaskNotesViewModel(IList<Note> Notes, IDictionary<string, string> NotebookPaths);

    /// <summary>The tasks that are linked to a note</summary>
    /// <param name="NewTaskIds">The ones that were just made, in the order of their lines</param>
    /// <param name="OpenTaskCount">For the menu, or null when it didn't change</param>
    public record NoteTasksOfProjectsViewModel(string NoteId, IList<string>? NewTaskIds = null, int? OpenTaskCount = null);

    /// <param name="Project">Null when it is shown already, or when there is none</param>
    public record TaskRowViewModel(ProjectTask Task, Project? Project = null);

    /// <param name="ProjectId">The project that the tasks go to, or null to choose one</param>
    public record AddTasksViewModel(string? ProjectId, IList<Project>? Projects = null);

    /// <param name="Projects">To choose from, for new tasks</param>
    public record TasksViewModel(IList<NoteTasksViewModel> Notes, IList<TaskRowViewModel> Tasks, IList<Project> Projects);

    public record TrashViewModel(NoteCardsViewModel Cards, IList<Project> Projects, IList<ProjectTask> Tasks);

    /// <summary>
    /// What the choices are called
    /// </summary>
    public static class TaskText
    {
        public static string Get(TaskEffort effort) => effort == TaskEffort.None ? "Unknown" : effort.ToString();

        public static string Get(TaskPriority priority) => priority.ToString();

        public static string Get(ProjectStatus status) => status == ProjectStatus.OnHold ? "On hold" : status.ToString();

        /// <summary>The class of its badge</summary>
        public static string GetColor(TaskPriority priority) => priority switch
        {
            TaskPriority.Urgent => "badge-danger",
            TaskPriority.Now => "badge-warning",
            TaskPriority.Next => "badge-primary",
            _ => "badge-secondary",
        };
    }
}
