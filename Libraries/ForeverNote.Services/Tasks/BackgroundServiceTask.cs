using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ForeverNote.Services.Tasks
{
    /// <summary>
    /// Runs one schedule task whenever it is due, for as long as the app runs
    /// </summary>
    public class BackgroundServiceTask : BackgroundService
    {
        // The table is read every time, so changes to it work without a restart. Short waits also keep the
        // schedule right when the computer has been asleep.
        private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(1);

        private readonly ScheduleTaskRegistration _registration;
        private readonly ScheduleTaskRunner _runner;
        private readonly ILogger<BackgroundServiceTask> _logger;

        public BackgroundServiceTask(ScheduleTaskRegistration registration, ScheduleTaskRunner runner, ILogger<BackgroundServiceTask> logger)
        {
            _registration = registration;
            _runner = runner;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await _runner.RunIfDue(_registration);
                }
                catch (Exception exc)
                {
                    // An exception that leaves this method would stop the whole app (e.g. when the database is down)
                    _logger.LogError(exc, "Could not check the schedule task '{Name}'", _registration.Name);
                }

                await Task.Delay(CheckInterval, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }
}
