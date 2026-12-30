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

        public CountUsageScheduleTask(UsageReport usageReport)
        {
            _usageReport = usageReport;
        }

        public Task Execute() => _usageReport.Count();
    }
}
