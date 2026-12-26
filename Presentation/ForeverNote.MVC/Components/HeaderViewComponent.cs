using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Components
{
    public class HeaderViewComponent : ViewComponent
    {
        public async Task<IViewComponentResult> InvokeAsync()
        {
            return View();
        }
    }
}
