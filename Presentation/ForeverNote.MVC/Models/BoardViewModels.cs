using ForeverNote.Core.Domain.Projects;
using ForeverNote.Services.Projects;

namespace ForeverNote.MVC.Models
{
    /// <summary>Something to choose in the filter</summary>
    /// <param name="Count">How many of its tasks aren't done</param>
    public record BoardChoice(string Value, string Name, int Count, bool IsChosen);

    public record BoardViewModel(TaskBoard Board, IList<BoardChoice> Projects, IList<BoardChoice> Tags)
    {
        /// <summary>The address with this filter</summary>
        public static string GetUrl(IEnumerable<string> projects, IEnumerable<string> tags)
        {
            // Without the first one, it would be the filter of the last time
            return "/tasks/board" + QueryString.Create(new[] { KeyValuePair.Create("filter", (string?)"true") }
                .Concat(projects.Select(x => KeyValuePair.Create("project", (string?)x)))
                .Concat(tags.Select(x => KeyValuePair.Create("tag", (string?)x))));
        }

        public string GetUrlWithout(BoardChoice choice) => GetUrl(Board.ProjectIds.Where(x => x != choice.Value), Board.Tags.Where(x => !x.Equals(choice.Value, StringComparison.OrdinalIgnoreCase)));

        /// <summary>Where a new task can go: only what the filter shows</summary>
        public IList<BoardChoice> ProjectsForNew => Board.ProjectIds.Count > 0
            ? Projects.Where(x => Board.IsChosen(x.Value)).ToList()
            // Not the ones on hold, because those aren't shown
            : Projects.Where(x => x.Value == TaskBoard.NO_PROJECT || Board.IsActive(x.Value)).OrderBy(x => x.Value != TaskBoard.NO_PROJECT).ToList();

        public static string GetName(TaskStage stage) => stage == TaskStage.ToDo ? "To Do" : stage.ToString();
    }

    public record BoardCardViewModel(TaskBoard Board, ProjectTask Task, TaskStage Stage);
}
