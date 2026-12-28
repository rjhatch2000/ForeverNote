using ForeverNote.Core.Domain.Users;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ForeverNote.Services.Authentication
{
    /// <summary>
    /// Keys that other programs sign in to the API with
    /// </summary>
    public interface IApiKeyService
    {
        /// <summary>
        /// Gets the keys of a user, the newest first
        /// </summary>
        IList<ApiKey> GetKeys(string userId);

        /// <summary>
        /// Makes a key
        /// </summary>
        /// <returns>The key. This is the only time that it can be shown.</returns>
        Task<string> Create(string userId, string name, bool hasFullAccess, bool canSeeAlerts);

        /// <summary>
        /// Finds a key that a program sent, and remembers that it was used
        /// </summary>
        /// <returns>Null when there is no such key, or its user can't sign in anymore</returns>
        Task<(ApiKey Key, User User)?> Use(string key);

        /// <summary>
        /// Changes whether a key of the user can see the alerts
        /// </summary>
        Task SetCanSeeAlerts(string userId, string id, bool canSeeAlerts);

        /// <summary>
        /// Deletes a key of the user, so it doesn't work anymore
        /// </summary>
        Task Delete(string userId, string id);
    }
}
