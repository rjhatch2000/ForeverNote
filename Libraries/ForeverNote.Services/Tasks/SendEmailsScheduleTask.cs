using ForeverNote.Services.Alerts;
using System.Threading.Tasks;

namespace ForeverNote.Services.Tasks
{
    /// <summary>
    /// Sends the emails that couldn't be sent right away
    /// </summary>
    public class SendEmailsScheduleTask : IScheduleTask
    {
        private readonly QueuedEmailSender _sender;

        public SendEmailsScheduleTask(QueuedEmailSender sender)
        {
            _sender = sender;
        }

        public Task Execute() => _sender.SendDue();
    }
}
