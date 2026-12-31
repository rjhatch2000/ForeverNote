using ForeverNote.Core.Domain.Messages;
using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Alerts;
using ForeverNote.Services.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    /// <summary>
    /// The subjects and texts of the emails. Only for administrators: people trust these emails, and a text can have any link.
    /// </summary>
    [Authorize]
    [RequireAdministrator]
    [Route("settings/email-texts")]
    public class EmailTextsController : Controller
    {
        private readonly EmailTemplates _templates;
        private readonly AccessLog _accessLog;

        public EmailTextsController(EmailTemplates templates, AccessLog accessLog)
        {
            _templates = templates;
            _accessLog = accessLog;
        }

        public static bool IsChanged(MessageTemplate template) =>
            template.IsHtml || template.Subject != template.DefaultSubject || template.Body != template.DefaultBody;

        [HttpGet("")]
        public IActionResult Index() => View(_templates.GetAll());

        [HttpGet("{kind}")]
        public IActionResult Edit(QueuedEmailKind kind)
        {
            return _templates.Get(kind) is { } template
                ? View(new EmailTextViewModel(kind, new(template.Subject, template.Body, template.IsHtml), IsChanged(template)))
                : NotFound();
        }

        [HttpPost("{kind}")]
        public async Task<IActionResult> Edit(QueuedEmailKind kind, string? subject, string? body, bool isHtml)
        {
            if (_templates.Get(kind) is not { } template)
                return NotFound();
            var content = new EmailContent(subject ?? "", body ?? "", isHtml);
            if (await _templates.Save(kind, content) is { } error)
            {
                ModelState.Clear();
                return View(new EmailTextViewModel(kind, EmailTemplates.Clean(content), IsChanged(template), error));
            }
            await _accessLog.Add("Changed the text of the email", EmailsController.GetName(kind));
            TempData["EmailTextMessage"] = "Saved.";
            return RedirectToAction(nameof(Edit), new { kind });
        }

        [HttpPost("{kind}/reset")]
        public async Task<IActionResult> Reset(QueuedEmailKind kind)
        {
            if (_templates.Get(kind) is not { } template)
                return NotFound();
            await _templates.Reset(template);
            await _accessLog.Add("Changed the text of the email", EmailsController.GetName(kind), "Back to the original");
            TempData["EmailTextMessage"] = "This is the original text again.";
            return RedirectToAction(nameof(Edit), new { kind });
        }

        /// <summary>
        /// How it looks with examples, without saving it
        /// </summary>
        [HttpPost("{kind}/preview")]
        public IActionResult Preview(QueuedEmailKind kind, string? subject, string? body, bool isHtml)
        {
            var content = EmailTemplates.Clean(new(subject ?? "", body ?? "", isHtml));
            var example = _templates.CreateExample(kind, content);
            return Json(new { error = EmailTemplates.GetError(kind, content), subject = example.Subject, body = example.Body, isHtml });
        }

        /// <summary>
        /// For when the editor changes to HTML or back
        /// </summary>
        [HttpPost("convert")]
        public IActionResult Convert(string? body, bool isHtml)
        {
            return Json(new { body = isHtml ? EmailTemplates.ToHtml(body) : EmailTemplates.ToText(EmailTemplates.Clean(new("", body ?? "", true)).Body) });
        }
    }
}
