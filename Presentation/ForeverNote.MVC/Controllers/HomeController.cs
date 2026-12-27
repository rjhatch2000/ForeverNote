using ForeverNote.MVC.Models;
using ForeverNote.Services.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;

namespace ForeverNote.MVC.Controllers
{
    [Authorize]
    public class HomeController : Controller
    {
        private readonly IForeverNoteAuthenticationService _authenticationService;

        public HomeController(
            IForeverNoteAuthenticationService authenticationService
        )
        {
            _authenticationService = authenticationService;
        }

        public async Task<IActionResult> Index()
        {
            //TODO: Need a way to set this via attributes... default should be everything requires login, but there could be an "AllowAnonymous" attribute either on the method or the class...
            //var user = await _authenticationService.GetAuthenticatedUser();
            //if (user == null || !user.Active)
            //    return Redirect("/login");

            return View();
        }

        [AllowAnonymous]
        [IgnoreAntiforgeryToken]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

        public IActionResult Test()
        {
            return Content("Works.");
        }
    }
}
