using System;

namespace ForeverNote.Core.Domain.Notes
{
    public enum NoteAlertDelivery
    {
        /// <summary>In the browser, and by email when no browser showed it</summary>
        BrowserOrEmail = 0,
        Both = 1,
        Browser = 2,
        Email = 3,
    }

    /// <summary>
    /// Something to be told about a note at a certain time. A note can have several.
    /// </summary>
    public class NoteAlert : BaseEntity, IUserOwned
    {
        public string UserId { get; set; }

        public string NoteId { get; set; }

        /// <summary>What to say besides the title of the note, or empty</summary>
        public string Message { get; set; }

        public NoteAlertDelivery Delivery { get; set; }

        /// <summary>The first time. The others are counted from here, so the 31st stays the 31st after a shorter month.</summary>
        public DateTime StartOnUtc { get; set; }

        /// <summary>Where it was made, so every day at 9:00 stays 9:00 when the clock changes</summary>
        public string TimeZoneId { get; set; }

        /// <summary>How often it comes back, like 2w. See NoteAlertTime. Null for once.</summary>
        public string Repeat { get; set; }

        /// <summary>Null when it doesn't go off anymore</summary>
        public DateTime? NextOnUtc { get; set; }

        /// <summary>The time for which it last went off. What is below is about that time.</summary>
        public DateTime? RangOnUtc { get; set; }

        /// <summary>Whether the pages show it, until someone dismisses it</summary>
        public bool IsRinging { get; set; }

        /// <summary>When a browser said that it showed it</summary>
        public DateTime? ShownOnUtc { get; set; }

        /// <summary>When the email has to go out, if it is still needed by then</summary>
        public DateTime? EmailTryOnUtc { get; set; }

        public int EmailTries { get; set; }

        public DateTime? EmailedOnUtc { get; set; }

        /// <summary>Why the email wasn't sent</summary>
        public string EmailError { get; set; }
    }
}
