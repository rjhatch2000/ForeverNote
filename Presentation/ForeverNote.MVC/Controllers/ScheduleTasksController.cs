using ForeverNote.Core.Infrastructure.Configuration;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    [Authorize]
    [Route("scheduletasks")]
    public class ScheduleTasksController : Controller
    {
        private const int MAX_MINUTES = 365 * 24 * 60;

        private readonly AppConfig _appConfig;
        private readonly IScheduleTaskService _scheduleTaskService;
        private readonly ScheduleTaskRunner _scheduleTaskRunner;

        public ScheduleTasksController(AppConfig appConfig, IScheduleTaskService scheduleTaskService, ScheduleTaskRunner scheduleTaskRunner)
        {
            _appConfig = appConfig;
            _scheduleTaskService = scheduleTaskService;
            _scheduleTaskRunner = scheduleTaskRunner;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            ViewData["IsSchedulerOff"] = _appConfig.DisableHostedService;
            return View((await _scheduleTaskService.GetAllTasks())
                .Where(_scheduleTaskRunner.IsRegistered)
                .OrderBy(x => x.ScheduleTaskName)
                .Select(x => new ScheduleTaskViewModel
                {
                    Task = x,
                    IsRunning = _scheduleTaskRunner.IsRunning(x),
                    NextRunUtc = ScheduleTaskRunner.GetNextRunUtc(x),
                })
                .ToList());
        }

        [HttpPost("save")]
        public async Task<IActionResult> Save(string taskId, bool enabled, int interval, int unitMinutes)
        {
            var task = await _scheduleTaskService.GetTaskById(taskId);
            if (task != null)
            {
                task.Enabled = enabled;

                // Keeps the interval when it isn't valid
                var minutes = (long)interval * unitMinutes;
                if (interval > 0 && minutes <= MAX_MINUTES && ScheduleTaskViewModel.Units.Any(x => x.Minutes == unitMinutes))
                    task.TimeInterval = (int)minutes;

                await _scheduleTaskService.UpdateTask(task);
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost("run")]
        public async Task<IActionResult> Run(string taskId)
        {
            var task = await _scheduleTaskService.GetTaskById(taskId);
            if (task != null)
                await _scheduleTaskRunner.Run(task);

            return RedirectToAction(nameof(Index));
        }
    }
}
