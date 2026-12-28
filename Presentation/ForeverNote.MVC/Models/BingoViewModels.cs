using ForeverNote.Core.Domain.Projects;
using ForeverNote.Services.Projects;

namespace ForeverNote.MVC.Models
{
    /// <param name="State">Null when there is no card</param>
    /// <param name="Reward">The one that was chosen, or null for a surprise or when it is gone</param>
    /// <param name="CanTakeReward">It wasn't taken in the meantime</param>
    /// <param name="Rewards">The ones that can be taken now</param>
    /// <param name="Hats">With how many of their tasks can be on a card</param>
    /// <param name="Error">Why there is no new card, or null</param>
    public record BingoViewModel(BingoState? State, ProjectTask? Reward, bool CanTakeReward, IList<ProjectTask> Rewards, IList<(Hat Hat, int Count)> Hats, string? Error);

    /// <param name="RewardTitle">Null for a surprise</param>
    public record PrintBingoViewModel(BingoState State, string? RewardTitle);
}
