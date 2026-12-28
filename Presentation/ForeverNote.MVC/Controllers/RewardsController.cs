using ForeverNote.Core.Domain.Projects;
using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Projects;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    /// <summary>
    /// Treats, which are earned by doing other tasks
    /// </summary>
    [Authorize]
    [Route("tasks/rewards")]
    public class RewardsController : Controller
    {
        private readonly RewardSetting _rewardSetting;
        private readonly RewardService _rewardService;
        private readonly HatService _hatService;
        private readonly ProjectService _projectService;

        public RewardsController(RewardSetting rewardSetting, RewardService rewardService, HatService hatService, ProjectService projectService)
        {
            _rewardSetting = rewardSetting;
            _rewardService = rewardService;
            _hatService = hatService;
            _projectService = projectService;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            var hat = new Hat { IsReward = true };
            var projects = await _projectService.GetProjects();
            var projectsById = projects.ToDictionary(x => x.Id);
            return View(new RewardsViewModel(
                await _rewardSetting.GetStatus(),
                (await _hatService.GetTasks(hat, BrowserDay.GetToday(Request))).Select(x => new TaskRowViewModel(x, projectsById.GetValueOrDefault(x.ProjectId ?? ""))).ToList(),
                await _hatService.GetRestingTasks(hat),
                projects));
        }

        /// <summary>
        /// Only how many rewards there are, after a task was checked
        /// </summary>
        [HttpGet("status")]
        public async Task<IActionResult> Status() => PartialView("_Status", await _rewardSetting.GetStatus());

        /// <summary>
        /// Starts, or changes how many tasks have to be done for a reward
        /// </summary>
        [HttpPost("save")]
        public async Task<IActionResult> Save(int every)
        {
            if (every is >= 1 and <= RewardPlan.MAX_EVERY)
                await _rewardSetting.Set(await _rewardSetting.Get() is { } plan ? await _rewardService.Change(plan, every) : new RewardPlan(every, DateTime.UtcNow));
            return RedirectToAction(nameof(Index));
        }

        [HttpPost("stop")]
        public async Task<IActionResult> Stop()
        {
            await _rewardSetting.Set(null);
            return RedirectToAction(nameof(Index));
        }
    }
}
