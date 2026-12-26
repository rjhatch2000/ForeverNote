namespace ForeverNote.Core.Caching.Constants
{
    //TODO: Need some cleanup at some point...
    public static partial class CacheKey
    {
        /// <summary>
        /// Key pattern to clear cache
        /// </summary>
        public static string NOTES_PATTERN_KEY => "ForeverNote.note.";

        /// <summary>
        /// Key for caching
        /// </summary>
        /// <remarks>
        /// {0} : note ID
        /// </remarks>
        public static string NOTES_BY_ID_KEY => "ForeverNote.note.id-{0}";

        /////// <summary>
        /////// Key for caching
        /////// </summary>
        /////// <remarks>
        /////// {0} : customer group IDs
        /////// {1} : store ident
        /////// </remarks>
        ////public static string NOTES_CUSTOMER_GROUP => "ForeverNote.note.cr-{0}-{1}";

        /////// <summary>
        /////// Key for caching
        /////// </summary>
        ////public static string NOTES_CUSTOMER_GROUP_PATTERN => "ForeverNote.note.cr";

        /// <summary>
        /// Key for caching
        /// </summary>
        public static string NOTES_HOMEPAGE_PATTERN => "ForeverNote.note.homepage";

        /////// <summary>
        /////// Key for caching
        /////// </summary>
        /////// <remarks>
        /////// {0} : customer ID
        /////// </remarks>
        ////public static string NOTES_CUSTOMER_TAG => "ForeverNote.note.ct-{0}";

        /////// <summary>
        /////// Key for caching
        /////// </summary>
        ////public static string NOTES_CUSTOMER_TAG_PATTERN => "ForeverNote.note.ct";

        /////// <summary>
        /////// Key for caching
        /////// </summary>
        /////// <remarks>
        /////// {0} : customer tag Id?
        /////// </remarks>
        ////public static string CUSTOMERTAGNOTES_ROLE_KEY => "ForeverNote.customertagnotes.tag-{0}";

        /////// <summary>
        /////// Key pattern to clear cache
        /////// {0} customer id
        /////// </summary>
        ////public static string NOTES_CUSTOMER_PERSONAL_KEY => "ForeverNote.note.personal-{0}";

        /////// <summary>
        /////// Key for caching
        /////// </summary>
        ////public static string NOTES_CUSTOMER_PERSONAL_PATTERN => "ForeverNote.note.personal";

        /////// <summary>
        /////// Key for cache 
        /////// {0} - customer id
        /////// {1} - note id
        /////// </summary>
        ////public static string CUSTOMER_NOTE_PRICE_KEY_ID => "ForeverNote.note.price-{0}-{1}";

        /// <summary>
        /// Key pattern to clear cache
        /// </summary>
        public static string NOTES_SHOWONHOMEPAGE => "ForeverNote.note.showonhomepage";

        /// <summary>
        /// Compare notes cookie name
        /// </summary>
        public static string NOTES_COMPARE_COOKIE_NAME => "ForeverNote.CompareProduct";

        /// <summary>
        /// Key for caching
        /// </summary>
        /// <remarks>
        /// {0} : store ID
        /// </remarks>
        public static string NOTETAG_COUNT_KEY => "ForeverNote.notetag.count-{0}";

        /// <summary>
        /// Key for all tags
        /// </summary>
        public static string NOTETAG_ALL_KEY => "ForeverNote.notetag.all";

        /// <summary>
        /// Key pattern to clear cache
        /// </summary>
        public static string NOTETAG_PATTERN_KEY => "ForeverNote.notetag.";

        /// <summary>
        /// Key for caching
        /// </summary>
        /// <remarks>
        /// {0} : customer id
        /// {1} : number
        /// </remarks>
        public static string RECENTLY_VIEW_NOTES_KEY => "ForeverNote.recentlyviewednotes-{0}-{1}";

        /// <summary>
        /// Key pattern to clear cache
        /// {0} customer id
        /// </summary>
        public static string RECENTLY_VIEW_NOTES_PATTERN_KEY => "ForeverNote.recentlyviewednotes-{0}";
    }
}
