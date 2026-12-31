using ForeverNote.Core.Domain.Messages;
using ForeverNote.Core.Domain.Users;
using ForeverNote.MVC.Factories;
using ForeverNote.Services.Alerts;
using ForeverNote.Services.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    /// <summary>
    /// The emails that wait, were sent or couldn't be sent. Never what is in them: that can be of someone else's notes, or let someone in.
    /// </summary>
    [Authorize]
    [RequirePermission(Permission.ManageSettings)]
    [Route("settings/emails")]
    public class EmailsController : Controller
    {
        private readonly EmailQueue _emailQueue;
        private readonly AccessLog _accessLog;

        public EmailsController(EmailQueue emailQueue, AccessLog accessLog)
        {
            _emailQueue = emailQueue;
            _accessLog = accessLog;
        }

        public static string GetName(QueuedEmailKind kind) => kind switch
        {
            QueuedEmailKind.Alert => "Alert of a note",
            QueuedEmailKind.PasswordReset => "Link for a new password",
            QueuedEmailKind.Invitation => "Invitation",
            QueuedEmailKind.Registration => "Registering",
            QueuedEmailKind.ExistingAccount => "Registering with an address that has an account",
            QueuedEmailKind.ApprovalAsked => "Someone waits for approval",
            QueuedEmailKind.Approved => "Account approved",
            QueuedEmailKind.Inactivity => "Inactive account",
            QueuedEmailKind.Test => "Test",
            _ => "Other",
        };

        [HttpGet("")]
        public IActionResult Index() => View(_emailQueue.GetLast());

        [HttpPost("retry")]
        public async Task<IActionResult> Retry()
        {
            await _emailQueue.Retry();
            TempData["EmailsMessage"] = "The app is trying again. Load the page again in a moment to see the result.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost("cancel")]
        public async Task<IActionResult> Cancel(string id)
        {
            if (await _emailQueue.Cancel(id) is { } email)
            {
                await _accessLog.Add("Cancelled an email to", email.To, GetName(email.Kind), email.UserId);
                TempData["EmailsMessage"] = "Cancelled.";
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
