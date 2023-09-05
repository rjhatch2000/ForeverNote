namespace ForeverNote.Core.Caching.Constants
{
    public static partial class CacheKey
    {

        #region Notebooks / Notes

        /// <summary>
        /// Key pattern to clear cache
        /// </summary>
        public static string NOTEBOOKS_PATTERN_KEY => "ForeverNote.notebook.";

        /// <summary>
        /// Key for caching
        /// </summary>
        /// <remarks>
        /// {0} : notebook ID
        /// </remarks>
        public static string NOTEBOOKS_BY_ID_KEY => "ForeverNote.notebook.id-{0}";

        /// <summary>
        /// Key for caching 
        /// </summary>
        /// <remarks>
        /// {0} : parent notebook ID
        /// {1} : include all levels (child)
        /// </remarks>
        public static string NOTEBOOKS_BY_PARENT_NOTEBOOK_ID_KEY => "ForeverNote.notebook.byparent-{0}-{1}";

        /// <summary>
        /// Key pattern to clear cache
        /// </summary>
        public static string NOTENOTEBOOKS_PATTERN_KEY => "ForeverNote.notenotebook.";

        /// <summary>
        /// Key for caching
        /// </summary>
        /// <remarks>
        /// {0} : show hidden records?
        /// {1} : notebook ID
        /// {2} : page index
        /// {3} : page size
        /// </remarks>
        public static string NOTENOTEBOOKS_ALLBYNOTEBOOKID_KEY => "ForeverNote.notenotebook.allbynotebookid-{0}-{1}-{2}-{3}";

        #endregion

        #region Settings

        /// <summary>
        /// Key for caching
        /// </summary>
        /// <remarks>
        /// {0} : key - settings name
        /// </remarks>
        public static string SETTINGS_BY_KEY => "ForeverNote.setting.{0}";

        /// <summary>
        /// Key pattern to clear cache
        /// </summary>
        public static string SETTINGS_PATTERN_KEY => "ForeverNote.setting.";

        #endregion

        #region Languages & localization

        /// <summary>
        /// Key for caching
        /// </summary>
        /// <remarks>
        /// {0} : language ID
        /// </remarks>
        public static string LANGUAGES_BY_ID_KEY => "ForeverNote.language.id-{0}";

        /// <summary>
        /// Key for caching
        /// </summary>
        /// <remarks>
        /// {0} : language code
        /// </remarks>
        public static string LANGUAGES_BY_CODE => "ForeverNote.language.code-{0}";

        /// <summary>
        /// Key for caching
        /// </summary>
        /// <remarks>
        /// {0} : show hidden records?
        /// </remarks>
        public static string LANGUAGES_ALL_KEY => "ForeverNote.language.all-{0}";

        /// <summary>
        /// Key pattern to clear cache
        /// </summary>
        public static string LANGUAGES_PATTERN_KEY => "ForeverNote.language.";

        /// <summary>
        /// Key for caching
        /// </summary>
        /// <remarks>
        /// {0} : language ID
        /// </remarks>
        public static string TRANSLATERESOURCES_ALL_KEY => "ForeverNote.translate.all-{0}";

        /// <summary>
        /// Key for caching
        /// </summary>
        /// <remarks>
        /// {0} : language ID
        /// {1} : resource key
        /// </remarks>
        public static string TRANSLATERESOURCES_BY_RESOURCENAME_KEY => "ForeverNote.translate.{0}-{1}";

        /// <summary>
        /// Key pattern to clear cache
        /// </summary>
        public static string TRANSLATERESOURCES_PATTERN_KEY => "ForeverNote.translate.";

        #endregion

        /// <summary>
        /// Key for caching
        /// </summary>
        /// <remarks>
        /// {0} : picture ID
        /// </remarks>
        public static string PICTURE_BY_ID => "ForeverNote.picture-{0}";

        /// <summary>
        /// Key for caching
        /// </summary>
        /// <remarks>
        /// {0} : picture ID
        /// {1} : target size
        /// {2} : showDefaultPicture
        /// {3} : storeLocation
        /// </remarks>
        public static string PICTURE_BY_KEY => "ForeverNote.picture-{0}-{1}-{2}-{3}";

        #region Seo

        /// <summary>
        /// Key for caching
        /// </summary>
        /// <remarks>
        /// {0} : entity ID
        /// {1} : entity name
        /// {2} : language ID
        /// </remarks>
        public static string URLEntity_ACTIVE_BY_ID_NAME_LANGUAGE_KEY => "ForeverNote.urlEntity.active.id-name-language-{0}-{1}-{2}";

        /// <summary>
        /// Key for caching
        /// </summary>
        public static string URLEntity_ALL_KEY => "ForeverNote.urlEntity.all";

        /// <summary>
        /// Key for caching
        /// </summary>
        /// <remarks>
        /// {0} : slug
        /// </remarks>
        public static string URLEntity_BY_SLUG_KEY => "ForeverNote.urlEntity.active.slug-{0}";

        /// <summary>
        /// Key pattern to clear cache
        /// </summary>
        public static string URLEntity_PATTERN_KEY = "ForeverNote.urlEntity.";

        #endregion

        ////#region Stores

        /////// <summary>
        /////// Key for caching
        /////// </summary>
        ////public static string STORES_ALL_KEY => "ForeverNote.stores.all";

        /////// <summary>
        /////// Key for caching
        /////// </summary>
        /////// <remarks>
        /////// {0} : store ID
        /////// </remarks>
        ////public static string STORES_BY_ID_KEY => "ForeverNote.stores.id-{0}";

        ////#endregion

        ////#region Tax

        /////// <summary>
        /////// Key for caching
        /////// </summary>
        ////public static string TAXNOTEBOOKS_ALL_KEY => "ForeverNote.taxnotebook.all";

        /////// <summary>
        /////// Key for caching
        /////// </summary>
        /////// <remarks>
        /////// {0} : tax notebook ID
        /////// </remarks>
        ////public static string TAXNOTEBOOKS_BY_ID_KEY => "ForeverNote.taxnotebook.id-{0}";

        /////// <summary>
        /////// Key pattern to clear cache
        /////// </summary>
        ////public static string TAXNOTEBOOKS_PATTERN_KEY => "ForeverNote.taxnotebook.";

        ////#endregion

        #region Pages

        /// <summary>
        /// Key for caching
        /// </summary>
        /// <remarks>
        /// {0} : store ID
        /// {1} : ignore ACL?
        /// </remarks>
        public static string PAGES_ALL_KEY => "ForeverNote.pages.all-{0}-{1}";

        /// <summary>
        /// Key for caching
        /// </summary>
        /// <remarks>
        /// {0} : page ID
        /// </remarks>
        public static string PAGES_BY_ID_KEY => "ForeverNote.pages.id-{0}";

        /// <summary>
        /// Key for caching
        /// </summary>
        /// <remarks>
        /// {0} : page system name
        /// {1} : store id
        /// </remarks>
        public static string PAGES_BY_SYSTEMNAME => "ForeverNote.pages.systemname-{0}-{1}";

        /// <summary>
        /// Key pattern to clear cache
        /// </summary>
        public static string PAGES_PATTERN_KEY => "ForeverNote.pages.";

        #endregion
    }
}
