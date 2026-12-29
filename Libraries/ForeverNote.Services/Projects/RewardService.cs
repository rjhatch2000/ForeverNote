using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Projects;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace ForeverNote.Services.Projects
{
    /// <summary>
    /// How rewards are earned. The tasks that were done since the start are counted, so nothing has to be kept when one is checked or unchecked.
    /// </summary>
    /// <param name="Every">How many tasks have to be done for a reward</param>
    /// <param name="StartedOnUtc">What was done before doesn't count</param>
    /// <param name="DoneBefore">Tasks toward the next reward from before the last change of this plan</param>
    /// <param name="RewardsBefore">Rewards that were left at the last change of this plan. Negative when too many were taken.</param>
    public record RewardPlan(int Every, DateTime StartedOnUtc, int DoneBefore = 0, int RewardsBefore = 0)
    {
        public const int DEFAULT_EVERY = 5;
        public const int MAX_EVERY = 100;
    }

    /// <param name="Progress">Tasks that were done toward the next reward</param>
    /// <param name="Available">Rewards that were earned and not taken. Negative when more were taken.</param>
    public record RewardStatus(int Every, int Progress, int Available)
    {
        public int Percent => Progress * 100 / Every;
    }

    /// <summary>
    /// Counts what was done, and the rewards that were taken: tasks that are marked as a reward, or are in such a project
    /// </summary>
    public class RewardService
    {
        private readonly IRepository<ProjectTask> _taskRepository;
        private readonly IRepository<Project> _projectRepository;
        private readonly IRepository<TaskCompletion> _completionRepository;

        public RewardService(IRepository<ProjectTask> taskRepository, IRepository<Project> projectRepository, IRepository<TaskCompletion> completionRepository)
        {
            _taskRepository = taskRepository;
            _projectRepository = projectRepository;
            _completionRepository = completionRepository;
        }

        public async Task<RewardStatus> GetStatus(RewardPlan plan)
        {
            var done = plan.DoneBefore + await Count(plan.StartedOnUtc, isReward: false);
            return new RewardStatus(plan.Every, done % plan.Every, plan.RewardsBefore + done / plan.Every - await Count(plan.StartedOnUtc, isReward: true));
        }

        /// <summary>
        /// Another number of tasks for a reward. What was earned stays, and what was done toward the next one.
        /// </summary>
        public async Task<RewardPlan> Change(RewardPlan plan, int every)
        {
            if (plan.Every == every)
                return plan;

            // Before counting. A task that is done in between counts twice instead of never.
            var now = DateTime.UtcNow;
            var status = await GetStatus(plan);
            // Not a reward by only changing the number
            return new RewardPlan(every, now, Math.Min(status.Progress, every - 1), status.Available);
        }

        // Also the ones in the trash, or cleaning up would take a reward away
        private async Task<int> Count(DateTime since, bool isReward)
        {
            var projects = await _projectRepository.Table.ToListAsync();
            ProjectTree.Link(projects);
            var rewardIds = projects.Where(x => x.IsInReward).Select(x => x.Id).ToList();
            var tasks = _taskRepository.Table.Where(x => (x.IsReward || (x.ProjectId != null && rewardIds.Contains(x.ProjectId))) == isReward);
            return await _completionRepository.Table.CountAsync(x => x.DoneOnUtc >= since && tasks.Any(task => task.Id == x.TaskId))
                // Of a repeating task, the last time is in both
                + await tasks.CountAsync(x => x.CompletedOnUtc >= since && !_completionRepository.Table.Any(c => c.TaskId == x.Id && c.DoneOnUtc == x.CompletedOnUtc));
        }

        /// <param name="project">Null when it has none</param>
        public static bool IsReward(ProjectTask task, Project project) => task.IsReward || project?.IsInReward == true;
    }
}
