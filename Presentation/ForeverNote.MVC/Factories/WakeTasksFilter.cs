using Microsoft.AspNetCore.Mvc.Filters;

namespace ForeverNote.MVC.Factories
{
    /// <summary>
    /// Before anything is shown or changed, so a page never has a repeating task that should be back already
    /// </summary>
    public class WakeTasksFilter : IAsyncActionFilter
    {
        private readonly LinkedTasks _linkedTasks;

        public WakeTasksFilter(LinkedTasks linkedTasks) => _linkedTasks = linkedTasks;

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            if (context.HttpContext.User.Identity?.IsAuthenticated == true)
                await _linkedTasks.Wake();
            _ = await next();
        }
    }
}
