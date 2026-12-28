using ForeverNote.Core.Data;
using ForeverNote.Core.Infrastructure.Configuration;
using ForeverNote.Services.Alerts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace ForeverNote.Services.Tasks
{
    public static class ScheduleTaskExtensions
    {
        /// <summary>
        /// Runs a task in the background of the app. It is added to the schedule_tasks table the first time;
        /// after that the table decides whether and how often it runs.
        /// </summary>
        /// <param name="timeInterval">Minutes between runs</param>
        public static IServiceCollection AddScheduleTask<T>(this IServiceCollection services, string name, int timeInterval)
            where T : class, IScheduleTask
        {
            var registration = new ScheduleTaskRegistration(typeof(T), name, timeInterval);
            _ = services.AddSingleton(registration);
            services.TryAddSingleton<ScheduleTaskRunner>();
            _ = services.AddScoped<IScheduleTask, T>();
            // Not AddHostedService: that adds only one service per type
            _ = services.AddSingleton<IHostedService>(provider =>
                provider.GetRequiredService<AppConfig>().DisableHostedService || !DataSettingsManager.DatabaseIsInstalled()
                    ? new DisabledService()
                    : ActivatorUtilities.CreateInstance<BackgroundServiceTask>(provider, registration));
            return services;
        }

        /// <summary>
        /// Lets the alerts of the notes go off, also when no page is open
        /// </summary>
        public static IServiceCollection AddAlerts(this IServiceCollection services)
        {
            return services.AddSingleton<IHostedService>(provider =>
                provider.GetRequiredService<AppConfig>().DisableHostedService || !DataSettingsManager.DatabaseIsInstalled()
                    ? new DisabledService()
                    : ActivatorUtilities.CreateInstance<AlertBackgroundService>(provider));
        }

        private sealed class DisabledService : IHostedService
        {
            public System.Threading.Tasks.Task StartAsync(System.Threading.CancellationToken cancellationToken) => System.Threading.Tasks.Task.CompletedTask;
            public System.Threading.Tasks.Task StopAsync(System.Threading.CancellationToken cancellationToken) => System.Threading.Tasks.Task.CompletedTask;
        }
    }
}
