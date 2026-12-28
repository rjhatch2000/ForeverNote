using ForeverNote.Core.Domain.Projects;
using ForeverNote.Services.Authentication;
using ForeverNote.Services.Common;
using ForeverNote.Services.Projects;
using System.Text.Json;

namespace ForeverNote.MVC.Factories
{
    /// <summary>
    /// The <see cref="RewardPlan"/> of the user
    /// </summary>
    public class RewardSetting
    {
        private const string ATTRIBUTE = "RewardPlan";

        private readonly IGenericAttributeService _genericAttributeService;
        private readonly IForeverNoteAuthenticationService _authenticationService;
        private readonly RewardService _rewardService;

        public RewardSetting(IGenericAttributeService genericAttributeService, IForeverNoteAuthenticationService authenticationService, RewardService rewardService)
        {
            _genericAttributeService = genericAttributeService;
            _authenticationService = authenticationService;
            _rewardService = rewardService;
        }

        /// <returns>Null when rewards aren't earned</returns>
        public async Task<RewardPlan?> Get()
        {
            var user = await _authenticationService.GetAuthenticatedUser();
            var text = user == null ? null : await _genericAttributeService.GetAttributesForEntity<string>(user, ATTRIBUTE);
            return string.IsNullOrEmpty(text) ? null : JsonSerializer.Deserialize<RewardPlan>(text);
        }

        /// <param name="plan">Null to stop</param>
        public async Task Set(RewardPlan? plan)
        {
            var user = await _authenticationService.GetAuthenticatedUser();
            if (user != null)
                await _genericAttributeService.SaveAttribute(user, ATTRIBUTE, plan == null ? "" : JsonSerializer.Serialize(plan));
        }

        /// <returns>Null when rewards aren't earned</returns>
        public async Task<RewardStatus?> GetStatus() => await Get() is { } plan ? await _rewardService.GetStatus(plan) : null;

        /// <summary>
        /// A reward that was won in another way. Taking one counts, so without this it would be one too many.
        /// </summary>
        public async Task Add()
        {
            if (await Get() is { } plan)
                await Set(plan with { RewardsBefore = plan.RewardsBefore + 1 });
        }

        /// <summary>
        /// Whether this task, which was just done, gave a reward
        /// </summary>
        /// <param name="project">Null when it has none</param>
        public async Task<bool> IsEarnedBy(ProjectTask task, Project? project)
        {
            return task.CompletedOnUtc != null && !RewardService.IsReward(task, project) && await GetStatus() is { Progress: 0, Available: > 0 };
        }
    }
}
