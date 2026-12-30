using ForeverNote.Core.Domain.Tasks;
using ForeverNote.Core.Domain.Users;
using ForeverNote.Core.Infrastructure.Configuration;
using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Tasks;
using ForeverNote.Services.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    [Authorize]
    [RequirePermission(Permission.ManageScheduledTasks)]
    [Route("scheduletasks")]
    public class ScheduleTasksController : Controller
    {
        private const int MAX_MINUTES = 365 * 24 * 60;

        private readonly AppConfig _appConfig;
        private readonly IScheduleTaskService _scheduleTaskService;
        private readonly ScheduleTaskRunner _scheduleTaskRunner;
        private readonly BackupFolders _backupFolders;
        private readonly AccessLog _accessLog;

        public ScheduleTasksController(AppConfig appConfig, IScheduleTaskService scheduleTaskService, ScheduleTaskRunner scheduleTaskRunner, BackupFolders backupFolders, AccessLog accessLog)
        {
            _appConfig = appConfig;
            _scheduleTaskService = scheduleTaskService;
            _scheduleTaskRunner = scheduleTaskRunner;
            _backupFolders = backupFolders;
            _accessLog = accessLog;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            ViewData["IsSchedulerOff"] = _appConfig.DisableHostedService;
            ViewData["SecondFolder"] = _backupFolders.SecondFolder;
            ViewData["IsOnSameDrive"] = _backupFolders.IsOnSameDrive;
            return View((await _scheduleTaskService.GetAllTasks())
                .Where(_scheduleTaskRunner.IsRegistered)
                .Where(x => _backupFolders.SecondFolder != null || !IsCopyTask(x))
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
                await _accessLog.Add("Changed the scheduled task", task.ScheduleTaskName, $"{(task.Enabled ? "On" : "Off")}, every {task.TimeInterval} minutes");
            }

            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// Changes the second backup folder, and copies the backups to it
        /// </summary>
        [HttpPost("secondfolder")]
        public async Task<IActionResult> SetSecondFolder(string folder)
        {
            var error = await _backupFolders.SetSecondFolder(folder);
            if (error != null)
            {
                TempData["SecondFolder"] = folder;
                TempData["SecondFolderError"] = error;
                return RedirectToAction(nameof(Index), null, "second-folder");
            }

            await _accessLog.Add("Changed the second backup folder", details: _backupFolders.SecondFolder ?? "None");

            // Also without a folder: that clears an old error
            var task = (await _scheduleTaskService.GetAllTasks()).FirstOrDefault(IsCopyTask);
            if (task != null)
                await _scheduleTaskRunner.Run(task);

            return RedirectToAction(nameof(Index));
        }

        private static bool IsCopyTask(ScheduleTask task) => task.Type == ScheduleTaskRegistration.GetTypeName(typeof(CopyBackupsScheduleTask));

        [HttpPost("run")]
        public async Task<IActionResult> Run(string taskId)
        {
            var task = await _scheduleTaskService.GetTaskById(taskId);
            if (task != null)
            {
                await _accessLog.Add("Started the scheduled task", task.ScheduleTaskName);
                await _scheduleTaskRunner.Run(task);
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
