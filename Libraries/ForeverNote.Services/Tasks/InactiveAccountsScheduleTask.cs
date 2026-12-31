using ForeverNote.Services.Users;
using System.Threading.Tasks;

namespace ForeverNote.Services.Tasks
{
    /// <summary>
    /// Emails who doesn't use their account anymore, and deletes it in the end
    /// </summary>
    public class InactiveAccountsScheduleTask : IScheduleTask
    {
        private readonly InactiveAccounts _inactiveAccounts;
        private readonly IScheduleTaskService _scheduleTaskService;

        public InactiveAccountsScheduleTask(InactiveAccounts inactiveAccounts, IScheduleTaskService scheduleTaskService)
        {
            _inactiveAccounts = inactiveAccounts;
            _scheduleTaskService = scheduleTaskService;
        }

        public async Task Execute()
        {
            var task = await _scheduleTaskService.GetTaskByType(ScheduleTaskRegistration.GetTypeName(GetType()));
            await _inactiveAccounts.Check(task?.LastSuccessUtc);
        }
    }
}
