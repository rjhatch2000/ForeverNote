using ForeverNote.Services.Authentication;
using ForeverNote.Services.Common;
using ForeverNote.Services.Notes;

namespace ForeverNote.MVC.Factories
{
    /// <summary>
    /// The order of the note lists that the user chose. It is stored with the user, so every browser has the same.
    /// </summary>
    public class NoteSortSetting
    {
        private const string ATTRIBUTE = "NoteOrderBy";

        public const eNoteOrderBy DEFAULT = eNoteOrderBy.UpdatedDateDescending;

        /// <summary>The orders that can be chosen, with their names</summary>
        public static readonly IReadOnlyDictionary<eNoteOrderBy, string> Choices = new Dictionary<eNoteOrderBy, string>
        {
            [eNoteOrderBy.UpdatedDateDescending] = "Last changed",
            [eNoteOrderBy.LastViewedOnDescending] = "Last opened",
            [eNoteOrderBy.CreatedDateDescending] = "Newest first",
            [eNoteOrderBy.CreatedDateAscending] = "Oldest first",
            [eNoteOrderBy.TitleAscending] = "Title A-Z",
            [eNoteOrderBy.TitleDescending] = "Title Z-A",
        };

        private readonly IGenericAttributeService _genericAttributeService;
        private readonly IForeverNoteAuthenticationService _authenticationService;

        public NoteSortSetting(IGenericAttributeService genericAttributeService, IForeverNoteAuthenticationService authenticationService)
        {
            _genericAttributeService = genericAttributeService;
            _authenticationService = authenticationService;
        }

        public async Task<eNoteOrderBy> Get()
        {
            var user = await _authenticationService.GetAuthenticatedUser();
            if (user == null)
                return DEFAULT;

            var value = await _genericAttributeService.GetAttributesForEntity<string>(user, ATTRIBUTE);
            return Enum.TryParse<eNoteOrderBy>(value, out var orderBy) && Choices.ContainsKey(orderBy) ? orderBy : DEFAULT;
        }

        public async Task Set(eNoteOrderBy orderBy)
        {
            var user = await _authenticationService.GetAuthenticatedUser();
            if (user != null && Choices.ContainsKey(orderBy))
                await _genericAttributeService.SaveAttribute(user, ATTRIBUTE, orderBy.ToString());
        }
    }
}
