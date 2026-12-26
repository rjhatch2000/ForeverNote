using Blazored.LocalStorage;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using System.Net;

namespace ForeverNote.Blazor.Services
{
    public class CookieManager
    {
        private const string COOKIE_PREFIX = "ForeverNote.";
        private const string USER_COOKIE = "User";

        ////private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ProtectedLocalStorage _protectedLocalStorage;
        private readonly ISyncLocalStorageService _localStorageService;

        public CookieManager(
            ProtectedLocalStorage protectedLocalStorage,
            ISyncLocalStorageService localStorageService
        )
        {
            ////_httpContextAccessor = httpContextAccessor;
            _protectedLocalStorage = protectedLocalStorage;
            _localStorageService = localStorageService;
        }

        ////public void TestCookie()
        ////{
        ////    Cookie cookie = new Cookie("test", "test");
        ////    cookie.Domain = _httpContextAccessor.HttpContext.Request.Host.Host;
        ////    new CookieContainer().Add(cookie);

        ////    var cookie2 = new Cookie("test", "test");
        ////    new CookieContainer().Add(cookie2);
        ////}

        /// <summary>
        /// Get user cookie
        /// </summary>
        /// <returns>String value of cookie</returns>
        protected async Task<string> GetUserCookieAsync()
        {
            var cookieName = $"{COOKIE_PREFIX}{USER_COOKIE}";
            //return _httpContextAccessor.HttpContext?.Request?.Cookies[cookieName];
            var result = await _protectedLocalStorage.GetAsync<string>(cookieName);
            return result.Success ? result.Value : null;
        }

        /// <summary>
        /// Set user cookie
        /// </summary>
        /// <param name="userGuid">Guid of the user</param>
        public async Task SetUserCookieAsync(Guid userGuid)
        {
            ////if (_httpContextAccessor.HttpContext?.Response?.HasStarted ?? true)
            ////    return;

            //delete current cookie value
            var cookieName = $"{COOKIE_PREFIX}{USER_COOKIE}";
            ////_httpContextAccessor.HttpContext.Response.Cookies.Delete(cookieName);
            _protectedLocalStorage.DeleteAsync(cookieName);

            //get date of cookie expiration
            var cookieExpires = 24; ////= _cookieSettings.CustomerCookieExpires;
            var cookieExpiresDate = DateTime.Now.AddHours(cookieExpires);

            //if passed guid is empty set cookie as expired
            if (userGuid == Guid.Empty)
                cookieExpiresDate = DateTime.Now.AddMonths(-1);

            //set new cookie value
            ////var options = new CookieOptions
            ////{
            ////    HttpOnly = true,
            ////    Expires = cookieExpiresDate,
            ////    Secure = true ////_webHelper.IsCurrentConnectionSecured()
            ////};
            ////_httpContextAccessor.HttpContext.Response.Cookies.Append(cookieName, userGuid.ToString(), options);

            ////await _protectedLocalStorage.SetAsync(cookieName, userGuid);
            _localStorageService.SetItem<string>(cookieName, userGuid.ToString());
        }
    }
}
