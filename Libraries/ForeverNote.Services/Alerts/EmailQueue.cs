using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Messages;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MimeKit;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ForeverNote.Services.Alerts
{
    /// <summary>
    /// The emails that have to be sent. They wait in queued_emails, so a problem with the mail server or a restart doesn't lose them.
    /// <see cref="QueuedEmailSender"/> sends them: right away, and otherwise with a schedule task.
    /// </summary>
    public class EmailQueue
    {
        public const int KEEP_DAYS = 30;
        public const int MAX_SHOWN = 100;
        private static readonly TimeSpan _maxDelay = TimeSpan.FromDays(1);

        private readonly IRepository<QueuedEmail> _repository;
        private readonly EmailSender _emailSender;
        private readonly EmailTemplates _templates;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<EmailQueue> _logger;
        private readonly IDataProtector _protector;

        public EmailQueue(IRepository<QueuedEmail> repository, EmailSender emailSender, EmailTemplates templates, IServiceScopeFactory scopeFactory, ILogger<EmailQueue> logger,
            IDataProtectionProvider dataProtectionProvider)
        {
            _repository = repository;
            _emailSender = emailSender;
            _templates = templates;
            _scopeFactory = scopeFactory;
            _logger = logger;
            // Some have a link that lets someone in. Those aren't readable anywhere else in the database or the backups either.
            _protector = dataProtectionProvider.CreateProtector("ForeverNote.QueuedEmail");
        }

        /// <param name="values">For the placeholders in the text, see <see cref="EmailTemplates"/></param>
        /// <param name="to">Null for the address on the Settings page</param>
        /// <param name="userId">Whose account it is for: without that account it isn't sent anymore</param>
        /// <param name="sourceId">What it is about, like the id of the alert</param>
        /// <param name="maxDelay">How long it is worth sending, a day at most</param>
        /// <param name="startsNow">False within a transaction. Call <see cref="Start"/> after it.</param>
        /// <returns>Why it can't be sent, or null when it is in the queue</returns>
        public async Task<string> Add(QueuedEmailKind kind, Dictionary<string, string> values, string to, string userId = null, string sourceId = null, TimeSpan? maxDelay = null, bool startsNow = true)
        {
            var settings = _emailSender.Settings;
            if (string.IsNullOrEmpty(settings.Host))
                return "Email isn't set up on the Settings page.";
            to ??= settings.To;
            if (!MailboxAddress.TryParse(to, out _))
                return $"{to} isn't an email address.";

            var content = _templates.Create(kind, values);
            if (content == null)
            {
                _logger.LogError("The table message_templates has no text for {Kind}", kind);
                return "The text of this email is missing.";
            }

            _ = await _repository.InsertAsync(new QueuedEmail
            {
                Kind = kind,
                // Someone waits for these
                Priority = kind is QueuedEmailKind.Inactivity ? QueuedEmailPriority.Low : QueuedEmailPriority.High,
                To = to,
                Subject = content.Subject,
                Body = _protector.Protect(content.Body),
                IsHtml = content.IsHtml,
                UserId = userId,
                SourceId = sourceId,
                ExpiresOnUtc = DateTime.UtcNow + (maxDelay < _maxDelay ? maxDelay.Value : _maxDelay),
            });
            if (startsNow)
                Start();
            return null;
        }

        /// <exception cref="System.Security.Cryptography.CryptographicException">The keys are gone, like after moving the app</exception>
        internal string GetBody(QueuedEmail email) => _protector.Unprotect(email.Body);

        /// <summary>
        /// Sends what is due, without waiting for it
        /// </summary>
        public void Start()
        {
            // It works for the app. With the request of a user it would only see what belongs to them.
            using (ExecutionContext.SuppressFlow())
            {
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await using var scope = _scopeFactory.CreateAsyncScope();
                        var sender = scope.ServiceProvider.GetRequiredService<QueuedEmailSender>();
                        if (await sender.IsEnabled())
                            await sender.SendDue();
                    }
                    catch (Exception exception)
                    {
                        // The schedule task tries it again
                        _logger.LogError(exception, "Could not send the emails that are waiting");
                    }
                });
            }
        }

        public bool IsWaiting(QueuedEmailKind kind, string userId)
        {
            return _repository.Table.Any(x => x.Kind == kind && x.UserId == userId && x.SentOnUtc == null && x.FailedOnUtc == null);
        }

        public (int Waiting, int Failed) Count()
        {
            return (_repository.Table.Count(x => x.SentOnUtc == null && x.FailedOnUtc == null), _repository.Table.Count(x => x.FailedOnUtc != null));
        }

        /// <summary>
        /// The ones that wait first, and then the last ones
        /// </summary>
        public IList<QueuedEmail> GetLast()
        {
            return _repository.Table.OrderByDescending(x => x.SentOnUtc == null && x.FailedOnUtc == null).ThenByDescending(x => x.CreatedOnUtc).Take(MAX_SHOWN).ToList();
        }

        /// <summary>
        /// Tries all that wait again now
        /// </summary>
        public async Task Retry()
        {
            await _repository.UpdateManyAsync(x => x.SentOnUtc == null && x.FailedOnUtc == null && x.DontSendBeforeDateUtc != null,
                UpdateBuilder<QueuedEmail>.Create().Set(x => x.DontSendBeforeDateUtc, null));
            Start();
        }

        /// <returns>The email, or null when it isn't waiting anymore</returns>
        public async Task<QueuedEmail> Cancel(string id)
        {
            var email = _repository.Table.FirstOrDefault(x => x.Id == id && x.SentOnUtc == null && x.FailedOnUtc == null);
            if (email != null)
                await _repository.DeleteManyAsync(x => x.Id == id && x.SentOnUtc == null);
            return email;
        }
    }
}
