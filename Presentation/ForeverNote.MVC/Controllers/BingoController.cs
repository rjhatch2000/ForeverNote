using ForeverNote.Core.Domain.Projects;
using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Projects;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    /// <summary>
    /// A card with tasks: a full line gives a reward
    /// </summary>
    [Authorize]
    [Route("hat/bingo")]
    public class BingoController : Controller
    {
        private readonly BingoService _bingoService;
        private readonly HatService _hatService;
        private readonly ProjectService _projectService;
        private readonly LinkedTasks _linkedTasks;
        private readonly RewardSetting _rewardSetting;

        public BingoController(BingoService bingoService, HatService hatService, ProjectService projectService, LinkedTasks linkedTasks, RewardSetting rewardSetting)
        {
            _bingoService = bingoService;
            _hatService = hatService;
            _projectService = projectService;
            _linkedTasks = linkedTasks;
            _rewardSetting = rewardSetting;
        }

        private DateOnly Today => BrowserDay.GetToday(Request);

        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            // There is always one
            _ = await _hatService.GetLastHat();
            var hats = new List<(Hat, int)>();
            foreach (var hat in await _hatService.GetHats())
                hats.Add((hat, (await _bingoService.GetTasks(hat, Today)).Count));

            var state = await _bingoService.GetState();
            var rewards = await _bingoService.GetRewards(Today);
            var reward = await _projectService.GetTask(state?.Card.RewardId ?? "");
            return View(new BingoViewModel(state, reward, rewards.Any(x => x.Id == reward?.Id), rewards, hats, TempData["BingoError"] as string));
        }

        /// <param name="rewardId">Empty for a surprise</param>
        [HttpPost("new")]
        public async Task<IActionResult> New(string? hatId, int size, string? rewardId)
        {
            var hat = await _hatService.GetHat(hatId ?? "");
            if (hat != null && BingoService.Sizes.Contains(size))
            {
                var reward = (await _bingoService.GetRewards(Today)).FirstOrDefault(x => x.Id == rewardId);
                if (!await _bingoService.Create(hat, size, reward?.Id, Today))
                    TempData["BingoError"] = $"\"{hat.Name}\" doesn't have enough tasks: this card needs {BingoService.GetTaskCount(size)}. Choose a smaller card or another hat.";
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost("draw")]
        public async Task<IActionResult> Draw()
        {
            if (await _bingoService.GetState() is { } state)
                await _bingoService.Draw(state);
            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// Other tasks instead of the ones that were deleted
        /// </summary>
        [HttpPost("refill")]
        public async Task<IActionResult> Refill()
        {
            if (await _bingoService.GetState() is { } state)
                await _bingoService.Refill(state.Card, state.Card.TaskIds.Where((_, i) => state.Squares[i].IsGone), Today);
            return RedirectToAction(nameof(Index));
        }

        [HttpPost("done")]
        public Task<IActionResult> Done(string taskId, string? timeZone) => SetDone(taskId, true, timeZone);

        [HttpPost("undo")]
        public Task<IActionResult> Undo(string taskId, string? timeZone) => SetDone(taskId, false, timeZone);

        private async Task<IActionResult> SetDone(string taskId, bool isDone, string? timeZone)
        {
            if (await _bingoService.GetState() is { } state && state.Squares.FirstOrDefault(x => x.Task?.Id == taskId) is { } square)
                await SetDone(square.Task, isDone, timeZone);
            return RedirectToAction(nameof(Index));
        }

        private async Task SetDone(ProjectTask task, bool isDone, string? timeZone)
        {
            await _projectService.SetDone(task, isDone, TaskRepeat.FindTimeZone(timeZone));
            await _projectService.SaveTask(task);
            _ = await _linkedTasks.Update(task);
        }

        /// <summary>
        /// Draws the surprise, or another reward when the chosen one is gone
        /// </summary>
        [HttpPost("reward")]
        public async Task<IActionResult> DrawReward()
        {
            var rewards = await _bingoService.GetRewards(Today);
            if (await _bingoService.GetState() is { IsBingo: true, Card: { RewardTakenOnUtc: null } card } && rewards.Count > 0 && !rewards.Any(x => x.Id == card.RewardId))
            {
                card.RewardId = rewards[Random.Shared.Next(rewards.Count)].Id;
                await _bingoService.Save(card);
            }
            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// The reward was taken, so it is done. One for each card.
        /// </summary>
        [HttpPost("take")]
        public async Task<IActionResult> Take(string? timeZone)
        {
            if (await _bingoService.GetState() is { IsBingo: true, Card: { RewardTakenOnUtc: null } card } &&
                (await _bingoService.GetRewards(Today)).FirstOrDefault(x => x.Id == card.RewardId) is { } reward)
            {
                card.RewardTakenOnUtc = DateTime.UtcNow;
                await _bingoService.Save(card);
                await _rewardSetting.Add();
                await SetDone(reward, true, timeZone);
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
