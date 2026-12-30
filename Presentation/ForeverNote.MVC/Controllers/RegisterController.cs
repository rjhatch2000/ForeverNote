using ForeverNote.Core.Domain.Users;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Authentication;
using ForeverNote.Services.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    /// <summary>
    /// For people without an account
    /// </summary>
    [AllowAnonymous]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class RegisterController : Controller
    {
        private const string MESSAGE = "RegisterMessage";

        private readonly AccountRegistration _registration;
        private readonly IForeverNoteAuthenticationService _authenticationService;

        public RegisterController(AccountRegistration registration, IForeverNoteAuthenticationService authenticationService)
        {
            _registration = registration;
            _authenticationService = authenticationService;
        }

        private bool IsClosed => _registration.Settings.Mode == RegistrationMode.Closed;

        [HttpGet("register")]
        public IActionResult Index() => IsClosed ? RedirectToAction("Index", "Login") : View(new RegisterViewModel());

        [HttpPost("register")]
        public async Task<IActionResult> Index(RegisterViewModel model)
        {
            if (IsClosed)
                return RedirectToAction("Index", "Login");

            if (_registration.ChecksEmail)
            {
                if (await _registration.SendLink(model.Email ?? "") is { } problem)
                    return ShowError(nameof(Index), model, problem);
                TempData[MESSAGE] = "Look in your mailbox. There is an email with a link to go on.";
                return RedirectToAction(nameof(Done));
            }

            if (!ModelState.IsValid)
                return View(model);
            var (user, error) = await _registration.Register(model.Email ?? "", model.Password ?? "");
            return user == null ? ShowError(nameof(Index), model, error) : await Finish(user);
        }

        [HttpGet("register/done")]
        public IActionResult Done() => TempData[MESSAGE] is string message ? View("Done", message) : RedirectToAction("Index", "Login");

        /// <summary>
        /// The link in an email. Only opening it changes nothing: programs that check emails do that too.
        /// </summary>
        [HttpGet("invitation/{code}")]
        public async Task<IActionResult> Invitation(string code)
        {
            if (await _registration.Find(code) is not { } invitation)
                return ShowBadLink();
            return View(new RegisterViewModel { Email = invitation.Email });
        }

        [HttpPost("invitation/{code}")]
        public async Task<IActionResult> Invitation(string code, RegisterViewModel model)
        {
            if (await _registration.Find(code) is not { } invitation)
                return ShowBadLink();
            // The account always gets the address of the invitation
            model.Email = invitation.Email;
            _ = ModelState.Remove(nameof(model.Email));
            if (!ModelState.IsValid)
                return View(model);
            var (user, error) = await _registration.Accept(code, model.Password ?? "");
            return user == null ? ShowError(nameof(Invitation), model, error) : await Finish(user);
        }

        private ViewResult ShowBadLink()
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return View("Done", "This link doesn't work anymore. Ask for a new one.");
        }

        private ViewResult ShowError(string view, RegisterViewModel model, string error)
        {
            ModelState.AddModelError("", error);
            return View(view, model);
        }

        private async Task<IActionResult> Finish(User user)
        {
            if (user.Active)
            {
                await _authenticationService.SignIn(user, true);
                return RedirectToAction("Index", "Home");
            }
            TempData[MESSAGE] = "Your account is waiting for the administrator to approve it. You can sign in after that.";
            return RedirectToAction(nameof(Done));
        }
    }
}
