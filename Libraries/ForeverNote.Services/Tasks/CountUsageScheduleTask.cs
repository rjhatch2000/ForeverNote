using ForeverNote.Services.Reports;
using System.Threading.Tasks;

namespace ForeverNote.Services.Tasks
{
    /// <summary>
    /// Counts what everyone has, for the reports. More than once a day, so a day also counts when the app only runs for a part of it.
    /// </summary>
    public class CountUsageScheduleTask : IScheduleTask
    {
        private readonly UsageReport _usageReport;
        private readonly ContentStore _contentStore;

        public CountUsageScheduleTask(UsageReport usageReport, ContentStore contentStore)
        {
            _contentStore = contentStore;
            _usageReport = usageReport;
        }

        public async Task Execute()
        {
            await _usageReport.Count();
            await _contentStore.MeasureSizes();
        }
    }
}
