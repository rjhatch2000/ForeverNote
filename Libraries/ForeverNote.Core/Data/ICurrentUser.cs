namespace ForeverNote.Core.Data
{
    /// <summary>
    /// Whose notes, notebooks, projects and so on can be seen and changed now
    /// </summary>
    public interface ICurrentUser
    {
        /// <summary>
        /// False for what the app does by itself, like the emails of alerts: that is for everyone.
        /// True for every request, also when nobody is signed in. Then there is nothing to see.
        /// </summary>
        bool IsRestricted { get; }

        /// <summary>Null when nobody is signed in</summary>
        string Id { get; }
    }

    public static class CurrentUserExtensions
    {
        /// <summary>
        /// A key for the cache, which the users share
        /// </summary>
        public static string GetCacheKey(this ICurrentUser user, string key) => $"{key}:user-{(user.IsRestricted ? user.Id : "all")}";
    }
}
