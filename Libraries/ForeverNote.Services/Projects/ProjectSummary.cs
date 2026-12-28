using ForeverNote.Core.Domain.Projects;

namespace ForeverNote.Services.Projects
{
    /// <param name="DoneLately">In the last 30 days</param>
    /// <param name="Next">The first task that can be done now, or null</param>
    public record ProjectSummary(Project Project, int Open, int Done, int DoneLately, ProjectTask Next)
    {
        public int Percent => Open + Done == 0 ? 0 : Done * 100 / (Open + Done);

        public string Progress => Open + Done == 0 ? "No tasks yet"
            : Project.IsOngoing ? $"{Open} open, {DoneLately} done in the last 30 days"
            : $"{Done} of {Open + Done} done";
    }
}
