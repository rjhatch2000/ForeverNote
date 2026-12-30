using ForeverNote.Core.Domain.Users;

namespace ForeverNote.MVC.Models
{
    /// <param name="Senders">The emails of who sent them, by id. Only for who manages accounts, and sees those of everyone.</param>
    public record InvitationsViewModel(IList<Invitation> Invitations, IReadOnlyDictionary<string, string> Senders, string? Email = null);
}
