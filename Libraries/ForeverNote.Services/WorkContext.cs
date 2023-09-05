using ForeverNote.Core;
using ForeverNote.Core.Domain.Localization;
using ForeverNote.Core.Domain.Users;
using ForeverNote.Core.Infrastructure.Configuration;
using ForeverNote.Services.Authentication;
using ForeverNote.Services.Common;
using ForeverNote.Services.Localization;
using ForeverNote.Services.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
////using Wangkanai.Detection.Services;

namespace ForeverNote.Services
{
    /// <summary>
    /// Represents work context for web application / current user / store / language / currency
    /// </summary>
    public class WorkContext : IWorkContext
    {
        #region Fields

        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IForeverNoteAuthenticationService _authenticationService;
        private readonly IApiAuthenticationService _apiAuthenticationService;
        ////private readonly ICurrencyService _currencyService;
        private readonly IUserService _userService;
        ////private readonly IGroupService _groupService;
        private readonly IGenericAttributeService _userFieldService;
        private readonly ILanguageService _languageService;
        ////private readonly IStoreHelper _storeHelper;
        ////private readonly IAclService _aclService;
        ////private readonly IVendorService _vendorService;
        ////private readonly IDetectionService _detectionService;

        ////private readonly LanguageSettings _languageSettings;
        ////private readonly TaxSettings _taxSettings;
        private readonly AppConfig _config;

        private User _cachedUser;
        private User _originalUserIfImpersonated;
        ////private Vendor _cachedVendor;
        private Language _cachedLanguage;
        ////private Currency _cachedCurrency;

        ////private TaxDisplayType _cachedTaxDisplayType;

        #endregion

        #region Ctor

        public WorkContext(
            IHttpContextAccessor httpContextAccessor,
            IForeverNoteAuthenticationService authenticationService,
            IApiAuthenticationService apiAuthenticationService,
            ////ICurrencyService currencyService,
            IUserService userService,
            ////IGroupService groupService,
            IGenericAttributeService userFieldService,
            ILanguageService languageService,
            ////IStoreHelper storeHelper,
            ////IAclService aclService,
            ////IVendorService vendorService,
            ////IDetectionService detectionService,
            ////LanguageSettings languageSettings,
            ////TaxSettings taxSettings,
            AppConfig config)
        {
            _httpContextAccessor = httpContextAccessor;
            _authenticationService = authenticationService;
            _apiAuthenticationService = apiAuthenticationService;
            ////_currencyService = currencyService;
            _userService = userService;
            ////_groupService = groupService;
            _userFieldService = userFieldService;
            _languageService = languageService;
            ////_storeHelper = storeHelper;
            ////_aclService = aclService;
            ////_vendorService = vendorService;
            ////_detectionService = detectionService;
            ////_languageSettings = languageSettings;
            ////_taxSettings = taxSettings;
            _config = config;
        }

        #endregion

        #region Utilities

        /// <summary>
        /// Get language from the requested page URL
        /// </summary>
        /// <returns>The found language</returns>
        protected virtual async Task<Language> GetLanguageFromUrl(IList<Language> languages)
        {
            if (_httpContextAccessor.HttpContext?.Request == null)
                return await Task.FromResult<Language>(null);

            var path = _httpContextAccessor.HttpContext.Request.Path.Value;
            if (string.IsNullOrEmpty(path))
                return await Task.FromResult<Language>(null);

            var firstSegment = path.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ??
                               string.Empty;
            if (string.IsNullOrEmpty(firstSegment))
                return await Task.FromResult<Language>(null);

            var language = languages.FirstOrDefault(urlLanguage =>
                urlLanguage.UniqueSeoCode.Equals(firstSegment, StringComparison.OrdinalIgnoreCase));

            if (language is not { Published: true } /*|| !_aclService.Authorize(language, CurrentStore.Id)*/)
                return await Task.FromResult<Language>(null);

            return language;
        }

        /// <summary>
        /// Get language from the request
        /// </summary>
        /// <returns>The found language</returns>
        protected virtual async Task<Language> GetLanguageFromRequest(IList<Language> languages)
        {
            if (_httpContextAccessor.HttpContext?.Request == null)
                return await Task.FromResult<Language>(null);

            //get request culture
            var requestCulture =
                _httpContextAccessor.HttpContext.Features.Get<IRequestCultureFeature>()?.RequestCulture;
            if (requestCulture == null)
                return await Task.FromResult<Language>(null);

            //try to get language by culture name
            var requestLanguage = languages.FirstOrDefault(language =>
                language.LanguageCulture.Equals(requestCulture.Culture.Name, StringComparison.OrdinalIgnoreCase));

            //check language availability
            if (requestLanguage is not { Published: true }
                ////|| !_aclService.Authorize(requestLanguage, CurrentStore.Id)
                )
                return await Task.FromResult<Language>(null);

            return requestLanguage;
        }

        protected virtual async Task<User> SetImpersonatedUser(User user)
        {
            //get impersonate user if required
            var impersonatedUserId =
                user.GetAttributeFromEntity<string>(SystemUserAttributeNames.ImpersonatedUserId);
            if (string.IsNullOrEmpty(impersonatedUserId)) return null;
            var impersonatedUser = await _userService.GetUserById(impersonatedUserId);
            if (impersonatedUser is not { Deleted: false, Active: true }) return null;
            //set impersonated user
            _originalUserIfImpersonated = user;
            return impersonatedUser;

        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the current user
        /// </summary>
        public virtual User CurrentUser => _cachedUser;

        /// <summary>
        /// Set the current user by Middleware
        /// </summary>
        /// <returns></returns>
        public virtual async Task<User> SetCurrentUser()
        {
            User user;
            //check whether request is made by a background (schedule) task
            if (_httpContextAccessor.HttpContext == null)
            {
                //in this case return built-in user record for background task
                user = await _userService.GetUserBySystemName(SystemUserNames.BackgroundTask);
                //if user comes from background task, doesn't need to create cookies
                if (user != null)
                {
                    //cache the found user
                    _cachedUser = user;
                    return user;
                }
            }

            //set user as a background task if method settled as AllowAnonymous
            var endpoint = _httpContextAccessor.HttpContext?.GetEndpoint();
            if (endpoint?.Metadata.GetMetadata<IAllowAnonymous>() != null)
            {
                user = await _userService.GetUserBySystemName(SystemUserNames.Anonymous);
                //if user comes from Anonymous method, doesn't need to create cookies
                if (user != null)
                {
                    //cache the found user
                    _cachedUser = user;
                    return user;
                }
            }

            //try to get registered user
            user = await _authenticationService.GetAuthenticatedUser();
            //if user is authenticated
            if (user != null)
            {
                //remove cookie TODO: This was commented out...
                ////await _authenticationService.SetUserGuid(Guid.Empty);

                //set if use impersonated session
                var impersonatedUser = await SetImpersonatedUser(user);
                if (impersonatedUser != null)
                    user = impersonatedUser;

                //cache the found user
                _cachedUser = user;


                return user;
            }

            //try to get api user
            user = await _apiAuthenticationService.GetAuthenticatedUser();
            //if user comes from api, doesn't need to create cookies
            if (user != null)
            {
                //set if use impersonated session
                var impersonatedUser = await SetImpersonatedUser(user);
                if (impersonatedUser != null)
                    user = impersonatedUser;

                //cache the found user
                _cachedUser = user;
                return user;
            }
            
            //////get guest user
            ////var guid = await _authenticationService.GetUserGuid();
            ////if (!string.IsNullOrEmpty(guid))
            ////{
            ////    if (Guid.TryParse(guid, out Guid userGuid))
            ////    {
            ////        //get user from guid (cannot not be registered)
            ////        var userByGuid = await _userService.GetUserByGuid(userGuid);
            ////        if (userByGuid != null 
            ////            ////&& !await _groupService.IsRegistered(userByGuid)
            ////            )
            ////            user = userByGuid;
            ////    }
            ////}
            
            ////if (user == null || user.Deleted || !user.Active)
            ////{
            ////    var isCrawler = _detectionService.Crawler?.IsCrawler;
            ////    //check whether request is made by a search engine, in this case return built-in user record for search engines
            ////    if (isCrawler.Value)
            ////        user = await _userService.GetUserBySystemName(SystemUserNames.SearchEngine);
            ////}

            if (user is { Deleted: false, Active: true })
                return _cachedUser = user;
            
            //////create guest if not exists
            ////user = await _userService.InsertGuestUser(CurrentStore);
            ////if (_httpContextAccessor?.HttpContext?.Request.GetTypedHeaders().Referer?.ToString() is { } referer)
            ////{
            ////    await _userFieldService.SaveField(user, SystemUserFieldNames.UrlReferrer, referer);
            ////}
            //////set user cookie
            ////await _authenticationService.SetUserGuid(user.UserGuid);
            //cache the found user
            return _cachedUser = user;
        }

        /// <summary>
        /// Set the current user
        /// </summary>
        /// <returns></returns>
        public virtual async Task<User> SetCurrentUser(User user)
        {
            if (user == null || user.Deleted || !user.Active)
            {
                //if the current user is null/not active then set background task user
                user = await _userService.GetUserBySystemName(SystemUserNames.BackgroundTask);
            }

            return _cachedUser = user ?? throw new Exception("No user could be loaded");
        }

        /// <summary>
        /// Gets the original user
        /// </summary>
        public virtual User OriginalUserIfImpersonated => _originalUserIfImpersonated;

        /////// <summary>
        /////// Gets the current vendor
        /////// </summary>
        ////public virtual Vendor CurrentVendor => _cachedVendor;

        /////// <summary>
        /////// Set the current vendor (logged-in manager)
        /////// </summary>
        ////public virtual async Task<Vendor> SetCurrentVendor(User user)
        ////{
        ////    if (user == null)
        ////        return await Task.FromResult<Vendor>(null);

        ////    if (string.IsNullOrEmpty(user.VendorId))
        ////        return await Task.FromResult<Vendor>(null);

        ////    //try to get vendor
        ////    var vendor = await _vendorService.GetVendorById(user.VendorId);

        ////    //check vendor availability
        ////    if (vendor == null || vendor.Deleted || !vendor.Active)
        ////        return await Task.FromResult<Vendor>(null);

        ////    //cache the found vendor
        ////    return _cachedVendor = vendor;
        ////}

        /// <summary>
        /// Gets or sets current user working language
        /// </summary>
        public virtual Language WorkingLanguage => _cachedLanguage;

        /// <summary>
        /// Set current user working language 
        /// </summary>
        public virtual async Task<Language> SetWorkingLanguage(Language language)
        {
            if (language != null)
                await _userFieldService.SaveAttribute(CurrentUser, SystemUserAttributeNames.LanguageId, language.Id
                    ////, CurrentStore.Id
                    );

            //then reset the cache value
            _cachedLanguage = null;

            return language;
        }

        /// <summary>
        /// Set current user working language by Middleware
        /// </summary>
        /// <param name="user"></param>
        /// <returns></returns>
        public virtual async Task<Language> SetWorkingLanguage(User user)
        {
            Language language = null;

            var adminAreaUrl =
                _httpContextAccessor.HttpContext?.Request.Path.StartsWithSegments(new PathString("/Admin"));
            var allStoreLanguages = await _languageService.GetAllLanguages(showHidden: adminAreaUrl ?? false);

            if (allStoreLanguages.Count == 1)
                return _cachedLanguage = allStoreLanguages.FirstOrDefault();

            if (_config.SeoFriendlyUrlsForLanguagesEnabled)
                language = await GetLanguageFromUrl(allStoreLanguages);

            //get current lang identifier
            var userLanguageId =
                user.GetAttributeFromEntity<string>(SystemUserAttributeNames.LanguageId
                ////, CurrentStore.Id
                );

            if (////_languageSettings.AutomaticallyDetectLanguage &&
                language == null && string.IsNullOrEmpty(userLanguageId))
            {
                language = await GetLanguageFromRequest(allStoreLanguages);
            }

            //check user language 
            var userLanguage = (language ??
                                    (!string.IsNullOrEmpty(userLanguageId)
                                        ? allStoreLanguages.FirstOrDefault(lang => lang.Id == userLanguageId)
                                        : 
                                        ////allStoreLanguages.FirstOrDefault(lang =>
                                        ////    //if the language for the current store not exist, then use the first
                                        ////    lang.Id == CurrentStore.DefaultLanguageId)
                                        ////)) ??
                                        allStoreLanguages.FirstOrDefault()
                                        )
                                        );

            //cache the language
            _cachedLanguage = userLanguage;

            //save the language identifier
            if (userLanguage != null && userLanguage.Id != userLanguageId)
            {
                await _userFieldService.SaveAttribute(user,
                    SystemUserAttributeNames.LanguageId, userLanguage.Id
                    ////, CurrentStore.Id
                    );
            }

            return _cachedLanguage ?? throw new Exception("No language could be loaded");
        }

        /////// <summary>
        /////// Get current user working currency
        /////// </summary>
        ////public virtual Currency WorkingCurrency => _cachedCurrency;

        /////// <summary>
        /////// Set current user working currency by Middleware
        /////// </summary>
        ////public virtual async Task<Currency> SetWorkingCurrency(User user)
        ////{
        ////    //return store currency when we're you are in admin panel
        ////    var adminAreaUrl =
        ////        _httpContextAccessor.HttpContext?.Request.Path.StartsWithSegments(new PathString("/Admin"));
        ////    if (adminAreaUrl.HasValue && adminAreaUrl.Value)
        ////    {
        ////        var primaryStoreCurrency = await _currencyService.GetPrimaryStoreCurrency();
        ////        if (primaryStoreCurrency != null)
        ////        {
        ////            _cachedCurrency = primaryStoreCurrency;
        ////            return primaryStoreCurrency;
        ////        }
        ////    }

        ////    var allStoreCurrencies = await _currencyService.GetAllCurrencies(storeId: CurrentStore?.Id);

        ////    if (allStoreCurrencies.Count == 1)
        ////        return _cachedCurrency = allStoreCurrencies.FirstOrDefault();

        ////    var userCurrencyId =
        ////        user.GetGenericAttributeFromEntity<string>(SystemUserFieldNames.CurrencyId, CurrentStore?.Id);

        ////    var userCurrency = (allStoreCurrencies.FirstOrDefault(currency => currency.Id == userCurrencyId) ?? (!string.IsNullOrEmpty(CurrentStore?.DefaultCurrencyId) ? allStoreCurrencies.FirstOrDefault(currency => currency.Id == CurrentStore.DefaultCurrencyId) : allStoreCurrencies.FirstOrDefault(currency => currency.Id == WorkingLanguage.DefaultCurrencyId))) ??
        ////                           allStoreCurrencies.FirstOrDefault();

        ////    //cache the currency
        ////    _cachedCurrency = userCurrency;

        ////    //save the currency identifier
        ////    if (userCurrency?.Id != userCurrencyId)
        ////    {
        ////        await _userFieldService.SaveField(user,
        ////            SystemUserFieldNames.CurrencyId, userCurrency?.Id, CurrentStore?.Id);
        ////    }

        ////    return _cachedCurrency ?? throw new Exception("No currency could be loaded");
        ////}

        /////// <summary>
        /////// Set user working currency
        /////// </summary>
        ////public virtual async Task<Currency> SetWorkingCurrency(Currency currency)
        ////{
        ////    //and save it
        ////    await _userFieldService.SaveField(CurrentUser,
        ////        SystemUserFieldNames.CurrencyId, currency.Id, CurrentStore.Id);

        ////    //then reset the cache value
        ////    _cachedCurrency = null;

        ////    return currency;
        ////}

        /////// <summary>
        /////// Gets or sets current tax display type
        /////// </summary>
        ////public virtual TaxDisplayType TaxDisplayType => _cachedTaxDisplayType;

        ////public virtual async Task<TaxDisplayType> SetTaxDisplayType(User user)
        ////{
        ////    TaxDisplayType taxDisplayType;

        ////    if (_taxSettings.AllowUsersToSelectTaxDisplayType && user != null)
        ////    {
        ////        var taxDisplayTypeId =
        ////            user.GetGenericAttributeFromEntity<int>(SystemUserFieldNames.TaxDisplayTypeId, CurrentStore.Id);
        ////        taxDisplayType = (TaxDisplayType)taxDisplayTypeId;
        ////    }
        ////    else
        ////    {
        ////        //or get the default tax display type
        ////        taxDisplayType = _taxSettings.TaxDisplayType;
        ////    }

        ////    //cache the value
        ////    _cachedTaxDisplayType = taxDisplayType;

        ////    return await Task.FromResult(_cachedTaxDisplayType);
        ////}


        ////public virtual async Task<TaxDisplayType> SetTaxDisplayType(TaxDisplayType taxDisplayType)
        ////{
        ////    //whether users are allowed to select tax display type
        ////    if (!_taxSettings.AllowUsersToSelectTaxDisplayType)
        ////        return await Task.FromResult(taxDisplayType);

        ////    //save passed value
        ////    await _userFieldService.SaveField(CurrentUser,
        ////        SystemUserFieldNames.TaxDisplayTypeId, (int)taxDisplayType, CurrentStore.Id);

        ////    //then reset the cache value
        ////    _cachedTaxDisplayType = taxDisplayType;
        ////    return taxDisplayType;
        ////}

        /////// <summary>
        /////// Gets the current store
        /////// </summary>
        ////public virtual Store CurrentStore => _storeHelper.StoreHost;

        /////// <summary>
        /////// Gets the current domain host
        /////// </summary>
        ////public virtual DomainHost CurrentHost => _storeHelper.DomainHost;

        #endregion
    }
}