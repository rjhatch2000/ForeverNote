using ForeverNote.Services.Projects;

namespace ForeverNote.MVC.Factories
{
    public static class BrowserDay
    {
        /// <summary>
        /// Which day it is where the browser is. It tells its time zone in a cookie, see site.js.
        /// </summary>
        public static DateOnly GetToday(HttpRequest request)
        {
            return TaskRepeat.GetDay(DateTime.UtcNow, GetTimeZone(request));
        }

        public static TimeZoneInfo GetTimeZone(HttpRequest request) => TaskRepeat.FindTimeZone(request.Cookies["timeZone"]);
    }
}
