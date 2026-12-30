using ForeverNote.Core.Caching;
using ForeverNote.Core.Data;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ForeverNote.API.Infrastructure.Owners
{
    /// <summary>
    /// The answer to a change that goes over a limit of the user, for all pages and the whole API. Nothing of it was saved.
    /// </summary>
    public class LimitFilter : IAsyncExceptionFilter
    {
        public const string VIEW_NAME = "LimitReached";

        private readonly ICacheBase _cacheBase;

        public LimitFilter(ICacheBase cacheBase)
        {
            _cacheBase = cacheBase;
        }

        public async Task OnExceptionAsync(ExceptionContext context)
        {
            if (context.Exception is not LimitException exception)
                return;
            // It can have the objects with the changes that weren't saved
            await _cacheBase.Clear();
            context.Result = AccessDenied.GetResult(context.HttpContext, exception.Message, VIEW_NAME);
            context.ExceptionHandled = true;
        }
    }
}
