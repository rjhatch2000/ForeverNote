using ForeverNote.Core.Domain.Messages;
using ForeverNote.Services.Alerts;

namespace ForeverNote.MVC.Models
{
    /// <param name="Content">As it is in the fields</param>
    public record EmailTextViewModel(QueuedEmailKind Kind, EmailContent Content, bool IsChanged, string? Error = null)
    {
        public IReadOnlyList<EmailPlaceholder> Placeholders => EmailTemplates.GetPlaceholders(Kind);
    }
}
