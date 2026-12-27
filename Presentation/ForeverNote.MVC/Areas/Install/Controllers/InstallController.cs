using ForeverNote.MVC.Areas.Install.Models;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Areas.Install.Controllers
{
    /// <summary>
    /// Only used by <see cref="InstallApp"/>. The real app has no route to it.
    /// </summary>
    [Area("Install")]
    public class InstallController : Controller
    {
        private readonly Installer _installer;
        private readonly IHostApplicationLifetime _lifetime;

        public InstallController(Installer installer, IHostApplicationLifetime lifetime)
        {
            _installer = installer;
            _lifetime = lifetime;
        }

        [HttpGet]
        public IActionResult Index()
        {
            return View(new InstallViewModel());
        }

        [HttpPost]
        public async Task<IActionResult> Index(InstallViewModel model)
        {
            if (ModelState.IsValid)
            {
                foreach (var (field, message) in await _installer.Install(model))
                    ModelState.AddModelError(field, message);
            }
            if (!ModelState.IsValid)
                return View(model);

            // Program.cs goes on with the real app, after the browser has this page
            Response.OnCompleted(() =>
            {
                _lifetime.StopApplication();
                return Task.CompletedTask;
            });
            return View("Finished", _installer);
        }
    }
}
