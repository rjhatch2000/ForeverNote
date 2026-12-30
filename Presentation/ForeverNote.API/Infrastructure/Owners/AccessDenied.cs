using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace ForeverNote.API.Infrastructure.Owners
{
    /// <summary>
    /// The answer to someone who is signed in, but may not do this: 403
    /// </summary>
    public static class AccessDenied
    {
        public const string VIEW_NAME = "AccessDenied";

        /// <returns>A page for who follows a link or sends a form, and only the message for a script or another program</returns>
        public static IActionResult GetResult(HttpContext context, string message, string viewName = VIEW_NAME)
        {
            context.Response.Headers.CacheControl = "no-store";
            if (context.Request.Path.StartsWithSegments("/api") || !context.Request.Headers.Accept.ToString().Contains("text/html"))
                return new ContentResult { StatusCode = StatusCodes.Status403Forbidden, Content = message, ContentType = "text/plain; charset=utf-8" };

            return new ViewResult
            {
                StatusCode = StatusCodes.Status403Forbidden,
                ViewName = viewName,
                ViewData = new ViewDataDictionary<string>(new EmptyModelMetadataProvider(), new ModelStateDictionary()) { Model = message },
            };
        }
    }
}
