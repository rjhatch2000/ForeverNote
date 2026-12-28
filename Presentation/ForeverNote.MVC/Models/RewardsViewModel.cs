using ForeverNote.Core.Domain.Projects;
using ForeverNote.Services.Projects;

namespace ForeverNote.MVC.Models
{
    /// <param name="Status">Null when rewards aren't earned</param>
    /// <param name="Rewards">The ones that can be taken now</param>
    /// <param name="Resting">The ones that were taken and come back, the first one first</param>
    /// <param name="Projects">To choose from, for new rewards</param>
    public record RewardsViewModel(RewardStatus? Status, IList<TaskRowViewModel> Rewards, IList<ProjectTask> Resting, IList<Project> Projects);
}
