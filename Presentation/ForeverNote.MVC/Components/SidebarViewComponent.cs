using ForeverNote.MVC.Models;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Components
{
    public class SidebarViewComponent : ViewComponent
    {
        public IViewComponentResult Invoke()
        {
            return View(new SidebarNavigationViewModel());
        }
    }
}
