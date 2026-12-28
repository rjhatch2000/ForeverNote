using ForeverNote.Services.Common;
using ForeverNote.Services.Authentication;
using System.Globalization;

namespace ForeverNote.MVC.Factories
{
    /// <summary>
    /// When the last weekly review was
    /// </summary>
    public class ReviewSetting
    {
        private const string ATTRIBUTE = "LastReviewUtc";

        private readonly IGenericAttributeService _genericAttributeService;
        private readonly IForeverNoteAuthenticationService _authenticationService;

        public ReviewSetting(IGenericAttributeService genericAttributeService, IForeverNoteAuthenticationService authenticationService)
        {
            _genericAttributeService = genericAttributeService;
            _authenticationService = authenticationService;
        }

        /// <returns>Null when there was none</returns>
        public async Task<DateTime?> GetLast()
        {
            var user = await _authenticationService.GetAuthenticatedUser();
            var text = user == null ? null : await _genericAttributeService.GetAttributesForEntity<string>(user, ATTRIBUTE);
            return DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time) ? time : null;
        }

        public async Task SetLast(DateTime time)
        {
            var user = await _authenticationService.GetAuthenticatedUser();
            if (user != null)
                await _genericAttributeService.SaveAttribute(user, ATTRIBUTE, time.ToString("O", CultureInfo.InvariantCulture));
        }
    }
}
