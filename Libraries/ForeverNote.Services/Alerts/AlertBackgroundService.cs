using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ForeverNote.Services.Alerts
{
    /// <summary>
    /// Lets alerts go off without a browser, and puts their emails in the queue. Not a schedule task: those are saved and logged at every
    /// run, and this one runs all the time.
    /// </summary>
    public class AlertBackgroundService : BackgroundService
    {
        private static readonly TimeSpan _interval = TimeSpan.FromSeconds(10);

        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<AlertBackgroundService> _logger;

        public AlertBackgroundService(IServiceProvider serviceProvider, ILogger<AlertBackgroundService> logger)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _serviceProvider.CreateScope();
                    var alerts = scope.ServiceProvider.GetRequiredService<NoteAlertService>();
                    await alerts.RingDue();
                    await alerts.QueueEmails(stoppingToken);
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    // Leaving this method would stop the whole app, for example when the database is down for a moment
                    _logger.LogError(exception, "Could not check the alerts");
                }
                catch (OperationCanceledException)
                {
                }

                await Task.Delay(_interval, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }
}
