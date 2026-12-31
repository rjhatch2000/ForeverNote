namespace ForeverNote.Core.Domain.Messages
{
    /// <summary>
    /// What an email is about. The page with the emails shows this and not the subject, which can have the title of a note.
    /// </summary>
    public enum QueuedEmailKind
    {
        Other = 0,
        Alert = 1,
        PasswordReset = 2,
        Invitation = 3,
        Registration = 4,
        ApprovalAsked = 5,
        Approved = 6,
        Inactivity = 7,
        /// <summary>Someone registered with the address of an account that exists</summary>
        ExistingAccount = 8,
        /// <summary>From the Settings page. This one isn't queued.</summary>
        Test = 9,
    }
}
