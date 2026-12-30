using ForeverNote.Core.Domain.Notes;

namespace ForeverNote.MVC.Models
{
    public class TagViewModel
    {
        public string Tag { get; set; } = null!;
        public NoteCardsViewModel Cards { get; set; } = null!;
    }
}
