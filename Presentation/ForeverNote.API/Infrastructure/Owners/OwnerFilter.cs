using ForeverNote.Core.Data;
using ForeverNote.Core.Data.Postgres;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace ForeverNote.API.Infrastructure.Owners
{
    /// <summary>
    /// Refuses a request about something of another user, for all pages and the whole API. ForeverNoteDbContext already hides what
    /// belongs to others, so without this it would look like it doesn't exist.
    /// </summary>
    public class OwnerFilter : IAsyncActionFilter, IExceptionFilter
    {
        private const string MESSAGE = "This belongs to another user.";

        private readonly OwnedIds _ownedIds;
        private readonly ICurrentUser _currentUser;

        public OwnerFilter(OwnedIds ownedIds, ICurrentUser currentUser)
        {
            _ownedIds = ownedIds;
            _currentUser = currentUser;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            if (_currentUser.Id != null && await _ownedIds.HasOfOthers(await GetValues(context), context.HttpContext.RequestAborted))
                context.Result = AccessDenied.GetResult(context.HttpContext, MESSAGE);
            else
                _ = await next();
        }

        /// <summary>
        /// When it was only found out while saving
        /// </summary>
        public void OnException(ExceptionContext context)
        {
            if (context.Exception is not NotOwnerException)
                return;
            context.Result = AccessDenied.GetResult(context.HttpContext, MESSAGE);
            context.ExceptionHandled = true;
        }

        // Every value that was sent, whatever its name, so an action can't forget to check one
        private static async Task<List<string>> GetValues(ActionExecutingContext context)
        {
            var request = context.HttpContext.Request;
            var values = context.RouteData.Values.Values.OfType<string>().Concat(request.Query.SelectMany(x => x.Value)).ToList();
            if (request.HasFormContentType)
                values.AddRange((await request.ReadFormAsync()).SelectMany(x => x.Value));
            foreach (var parameter in context.ActionDescriptor.Parameters.Where(x => x.BindingInfo?.BindingSource == BindingSource.Body))
            {
                if (context.ActionArguments.TryGetValue(parameter.Name, out var model) && model != null)
                {
                    values.AddRange(model.GetType().GetProperties().Where(x => x.CanRead && x.GetIndexParameters().Length == 0)
                        .SelectMany(x => x.GetValue(model) switch { string text => [text], IEnumerable<string> texts => texts, _ => [] }));
                }
            }
            // Some fields have many ids, with commas
            return values.Where(x => x != null).SelectMany(x => x!.Split(',', StringSplitOptions.TrimEntries)).Where(OwnedIds.IsId).ToList();
        }
    }

    public static class OwnerExtensions
    {
        /// <summary>
        /// Gives an error for what belongs to another user
        /// </summary>
        public static void AddOwners(this IServiceCollection services)
        {
            // Before the other filters
            _ = services.Configure<MvcOptions>(options => options.Filters.Add<OwnerFilter>(-1000));
        }

        /// <summary>
        /// Tells who is over a limit of their roles what that is
        /// </summary>
        public static void AddLimits(this IServiceCollection services)
        {
            _ = services.Configure<MvcOptions>(options => options.Filters.Add<LimitFilter>());
        }
    }
}
