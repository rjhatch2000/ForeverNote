using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Domain.Projects;

namespace ForeverNote.MVC.Models
{
    /// <param name="Tasks">The ones that are linked to it</param>
    public record PrintNoteViewModel(Note Note, IList<string> NotebookPath, IList<TaskRowViewModel> Tasks);

    public record PrintProjectViewModel(Project Project, IList<TaskRowViewModel> Open, IList<TaskRowViewModel> Done);

    /// <param name="Groups">With the name of the project, or one without a name when they are in another order</param>
    public record PrintTasksViewModel(IList<(string? Name, IList<TaskRowViewModel> Tasks)> Groups, string Url);

    /// <param name="Tasks">Those for all days of the week</param>
    /// <param name="Days">The first one is today</param>
    public record PrintDailyViewModel(IList<ProjectTask> Tasks, IList<DateOnly> Days);
}
