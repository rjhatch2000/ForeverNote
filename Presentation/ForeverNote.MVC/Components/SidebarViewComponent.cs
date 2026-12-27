using ForeverNote.Core.Domain.Common;
using ForeverNote.MVC.Models;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Components
{
    public class SidebarViewComponent : ViewComponent
    {
        private readonly NoteAppSettings _noteAppSettings;

        public SidebarViewComponent(NoteAppSettings noteAppSettings)
        {
            _noteAppSettings = noteAppSettings;
        }

        public IViewComponentResult Invoke()
        {
            return View(new SidebarNavigationViewModel { CompanyName = _noteAppSettings.AppName });
        }
    }
}
