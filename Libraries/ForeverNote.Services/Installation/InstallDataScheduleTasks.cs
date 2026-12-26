using ForeverNote.Core.Domain.Tasks;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ForeverNote.Services.Installation
{
    public partial class InstallationService
    {
        protected virtual async Task InstallScheduleTasks()
        {
            //these tasks are default - they are created in order to insert them into database
            //and nothing above it
            //there is no need to send arguments into ctor - all are null
            var tasks = new List<ScheduleTask>
            {
            new ScheduleTask
            {
                    ScheduleTaskName = "Send emails",
                    Type = "ForeverNote.Business.System.Services.BackgroundServices.ScheduleTasks.QueuedMessagesSendScheduleTask, ForeverNote.Business.System",
                    Enabled = true,
                    StopOnError = false,
                    TimeInterval = 1
                },
                new ScheduleTask
                {
                    ScheduleTaskName = "Delete guests",
                    Type = "ForeverNote.Business.System.Services.BackgroundServices.ScheduleTasks.DeleteGuestsScheduleTask, ForeverNote.Business.System",
                    Enabled = true,
                    StopOnError = false,
                    TimeInterval = 1440
                },
                new ScheduleTask
                {
                    ScheduleTaskName = "Clear cache",
                    Type = "ForeverNote.Business.System.Services.BackgroundServices.ScheduleTasks.ClearCacheScheduleTask, ForeverNote.Business.System",
                    Enabled = false,
                    StopOnError = false,
                    TimeInterval = 120
                },
                new ScheduleTask
                {
                    ScheduleTaskName = "Clear log",
                    Type = "ForeverNote.Business.System.Services.BackgroundServices.ScheduleTasks.ClearLogScheduleTask, ForeverNote.Business.System",
                    Enabled = false,
                    StopOnError = false,
                    TimeInterval = 1440
                },
                new ScheduleTask
                {
                    ScheduleTaskName = "Update currency exchange rates",
                    Type = "ForeverNote.Business.System.Services.BackgroundServices.ScheduleTasks.UpdateExchangeRateScheduleTask, ForeverNote.Business.System",
                    Enabled = true,
                    StopOnError = false,
                    TimeInterval = 1440
                },
                new ScheduleTask
                {
                    ScheduleTaskName = "Generate sitemap XML file",
                    Type = "ForeverNote.Business.System.Services.BackgroundServices.ScheduleTasks.GenerateSitemapXmlTask, ForeverNote.Business.System",
                    Enabled = false,
                    StopOnError = false,
                    TimeInterval = 10080
                },                
                new ScheduleTask
                {
                    ScheduleTaskName = "End of the auctions",
                    Type = "ForeverNote.Business.System.Services.BackgroundServices.ScheduleTasks.EndAuctionsTask, ForeverNote.Business.System",
                    Enabled = false,
                    StopOnError = false,
                    TimeInterval = 60
                },
                new ScheduleTask
                {
                    ScheduleTaskName = "Cancel unpaid and pending orders",
                    Type = "ForeverNote.Business.System.Services.BackgroundServices.ScheduleTasks.CancelOrderScheduledTask, ForeverNote.Business.System",
                    Enabled = false,
                    StopOnError = false,
                    TimeInterval = 1440
                },
            };
            await _scheduleTaskRepository.InsertAsync(tasks);
        }
    }
}
