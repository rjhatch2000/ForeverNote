using System;
using System.Collections.Generic;

namespace ForeverNote.Core.Domain.Messages
{
    /// <summary>
    /// Represents an email item
    /// </summary>
    public partial class QueuedEmail : BaseEntity
    {
        public QueuedEmail()
        {
            this.AttachedDownloads = new List<string>();
        }
        /// <summary>
        /// Gets or sets the priority
        /// </summary>
        public int PriorityId { get; set; }

        /// <summary>
        /// Gets or sets the From property
        /// </summary>
        public string From { get; set; }

        /// <summary>
        /// Gets or sets the FromName property
        /// </summary>
        public string FromName { get; set; }

        /// <summary>
        /// Gets or sets the To property
        /// </summary>
        public string To { get; set; }

        /// <summary>
        /// Gets or sets the ToName property
        /// </summary>
        public string ToName { get; set; }

        /// <summary>
        /// Gets or sets the ReplyTo property
        /// </summary>
        public string ReplyTo { get; set; }

        /// <summary>
        /// Gets or sets the ReplyToName property
        /// </summary>
        public string ReplyToName { get; set; }

        /// <summary>
        /// Gets or sets the CC
        /// </summary>
        public string CC { get; set; }

        /// <summary>
        /// Gets or sets the Bcc
        /// </summary>
        public string Bcc { get; set; }

        /// <summary>
        /// Gets or sets the subject
        /// </summary>
        public string Subject { get; set; }

        /// <summary>
        /// Gets or sets the body, encrypted. It is removed when the email was sent, like the subject.
        /// </summary>
        public string Body { get; set; }

        /// <summary>
        /// Gets or sets the attachment file path (full file path)
        /// </summary>
        public string AttachmentFilePath { get; set; }

        /// <summary>
        /// Gets or sets the attachment file name. If specified, then this file name will be sent to a recipient. Otherwise, "AttachmentFilePath" name will be used.
        /// </summary>
        public string AttachmentFileName { get; set; }

        /// <summary>
        /// Gets or sets the download identifiers of attached file
        /// </summary>
        public IList<string> AttachedDownloads { get; set; }

        /// <summary>
        /// Gets or sets the date and time in UTC before which this email should not be sent
        /// </summary>
        public DateTime? DontSendBeforeDateUtc { get; set; }

        /// <summary>
        /// Gets or sets the send tries
        /// </summary>
        public int SentTries { get; set; }

        /// <summary>
        /// Gets or sets the sent date and time
        /// </summary>
        public DateTime? SentOnUtc { get; set; }

        /// <summary>
        /// Gets or sets the used email account identifier
        /// </summary>
        public string EmailAccountId { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the body is HTML
        /// </summary>
        public bool IsHtml { get; set; }

        /// <summary>
        /// Gets or sets what it is about
        /// </summary>
        public QueuedEmailKind Kind { get; set; }

        /// <summary>
        /// Gets or sets the user whose account it is for, or null for someone without one
        /// </summary>
        public string UserId { get; set; }

        /// <summary>
        /// Gets or sets the id of what it is about, like an alert, or null
        /// </summary>
        public string SourceId { get; set; }

        /// <summary>
        /// Gets or sets until when it is worth sending
        /// </summary>
        public DateTime ExpiresOnUtc { get; set; }

        /// <summary>
        /// Gets or sets when the app stopped trying, or null
        /// </summary>
        public DateTime? FailedOnUtc { get; set; }

        /// <summary>
        /// Gets or sets why it wasn't sent
        /// </summary>
        public string LastError { get; set; }

        /// <summary>
        /// Gets or sets the priority
        /// </summary>
        public QueuedEmailPriority Priority
        {
            get
            {
                return (QueuedEmailPriority)this.PriorityId;
            }
            set
            {
                this.PriorityId = (int)value;
            }
        }

    }
}
