using ForeverNote.Core.Domain.Tasks;
using ForeverNote.Services.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LogLevel = ForeverNote.Core.Domain.Logging.LogLevel;

namespace ForeverNote.Services.Tasks
{
    /// <summary>
    /// Runs the schedule tasks, each of them one at a time. The schedule_tasks table has their settings and results.
    /// </summary>
    public class ScheduleTaskRunner
    {
        private const int RETRY_MINUTES = 60;

        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<ScheduleTaskRunner> _logger;
        private readonly Dictionary<string, (ScheduleTaskRegistration Registration, SemaphoreSlim Lock)> _tasks;

        public ScheduleTaskRunner(
            IServiceProvider serviceProvider,
            ILogger<ScheduleTaskRunner> logger,
            IEnumerable<ScheduleTaskRegistration> registrations
        )
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
            _tasks = registrations.ToDictionary(x => x.TypeName, x => (x, new SemaphoreSlim(1, 1)));
        }

        /// <summary>
        /// Whether the app has the code of the task
        /// </summary>
        public bool IsRegistered(ScheduleTask task) => _tasks.ContainsKey(task.Type ?? "");

        public bool IsRunning(ScheduleTask task) => IsRegistered(task) && _tasks[task.Type].Lock.CurrentCount == 0;

        /// <summary>
        /// Whether the last run failed, and that isn't because someone has turned the task off since
        /// </summary>
        public bool IsFailing(ScheduleTask task)
        {
            return IsRegistered(task) && task.LastNonSuccessEndUtc != null && (task.Enabled || task.StopOnError);
        }

        /// <summary>
        /// When the task has to run again (now or in the past when it is due), if it is enabled
        /// </summary>
        public static DateTime GetNextRunUtc(ScheduleTask task)
        {
            if (task.LastStartUtc == null)
                return DateTime.UtcNow;

            var interval = Math.Max(task.TimeInterval, 1);
            // Try again sooner when it failed, or when the app stopped halfway
            var isSuccess = task.LastSuccessUtc >= task.LastStartUtc;
            return task.LastStartUtc.Value.AddMinutes(isSuccess ? interval : Math.Min(interval, RETRY_MINUTES));
        }

        public async Task RunIfDue(ScheduleTaskRegistration registration)
        {
            using var scope = _serviceProvider.CreateScope();
            var scheduleTaskService = scope.ServiceProvider.GetRequiredService<IScheduleTaskService>();

            var task = await scheduleTaskService.GetTaskByType(registration.TypeName)
                ?? await scheduleTaskService.InsertTask(new ScheduleTask
                {
                    ScheduleTaskName = registration.Name,
                    Type = registration.TypeName,
                    Enabled = true,
                    TimeInterval = registration.TimeInterval,
                });

            var isLeasedByOther = !string.IsNullOrEmpty(task.LeasedByMachineName) && task.LeasedByMachineName != Environment.MachineName;
            if (task.Enabled && !isLeasedByOther && GetNextRunUtc(task) <= DateTime.UtcNow)
                await Run(task);
        }

        /// <summary>
        /// Runs the task now, even if it isn't enabled. Does nothing when it is running already.
        /// The result is in the table; an error in the task isn't thrown.
        /// </summary>
        public async Task Run(ScheduleTask task)
        {
            if (!IsRegistered(task))
                return;

            var (registration, taskLock) = _tasks[task.Type];
            if (!await taskLock.WaitAsync(0))
                return;

            try
            {
                // It works for the app, also when a user starts it from a page. With the request of that user it would only
                // see what belongs to them.
                Task run;
                using (ExecutionContext.SuppressFlow())
                {
                    run = Task.Run(async () =>
                    {
                        using var scope = _serviceProvider.CreateScope();
                        await Run(task.Id, registration.TaskType, scope.ServiceProvider);
                    });
                }
                await run;
            }
            finally
            {
                _ = taskLock.Release();
            }
        }

        private async Task Run(string taskId, Type taskType, IServiceProvider provider)
        {
            var scheduleTaskService = provider.GetRequiredService<IScheduleTaskService>();
            var task = await scheduleTaskService.GetTaskById(taskId);
            if (task == null)
                return;

            // Saved first, so another instance of the app doesn't start it too
            task.LastStartUtc = DateTime.UtcNow;
            await scheduleTaskService.UpdateTask(task);

            Exception error = null;
            try
            {
                await provider.GetServices<IScheduleTask>().First(x => x.GetType() == taskType).Execute();
                _logger.LogInformation("Schedule task '{Name}' is done", task.ScheduleTaskName);
            }
            catch (Exception exc)
            {
                error = exc;
                _logger.LogError(exc, "Error while running the schedule task '{Name}'", task.ScheduleTaskName);
            }

            // It may have been changed in the meantime
            task = await scheduleTaskService.GetTaskById(taskId);
            if (task == null)
                return;

            task.LastError = error?.Message;
            if (error == null)
            {
                task.LastSuccessUtc = DateTime.UtcNow;
                task.LastNonSuccessEndUtc = null;
            }
            else
            {
                task.LastNonSuccessEndUtc = DateTime.UtcNow;
                task.Enabled = task.Enabled && !task.StopOnError;
            }
            await scheduleTaskService.UpdateTask(task);

            if (error != null)
            {
                await provider.GetRequiredService<Logging.ILogger>()
                    .InsertLog(LogLevel.Error, $"Error while running the '{task.ScheduleTaskName}' schedule task", error.ToString());
            }
        }
    }
}
