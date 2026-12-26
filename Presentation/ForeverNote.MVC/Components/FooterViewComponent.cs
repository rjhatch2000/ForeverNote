using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Components
{
    public class FooterViewComponent : ViewComponent
    {
        public async Task<IViewComponentResult> InvokeAsync()
        {
            return View();
        }
    }
}
