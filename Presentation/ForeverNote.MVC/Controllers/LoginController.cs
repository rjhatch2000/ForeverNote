using ForeverNote.MVC.Models;
using ForeverNote.Services.Authentication;
using ForeverNote.Services.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    public class LoginController : Controller
    {
        private readonly IForeverNoteAuthenticationService _foreverNoteAuthenticationService;
        private readonly IUserManagerService _userManagerService;
        private readonly IUserService _userService;

        public LoginController(
            IForeverNoteAuthenticationService foreverNoteAuthenticationService,
            IUserManagerService userManagerService,
            IUserService userService
        )
        {
            _foreverNoteAuthenticationService = foreverNoteAuthenticationService;
            _userManagerService = userManagerService;
            _userService = userService;
        }

        public IActionResult Index()
        {
            var model = new LoginViewModel();
            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            var loginResults = await _userManagerService.LoginUser(model.Email, model.Password);

            if (loginResults == Core.Domain.Users.UserLoginResults.Successful)
            {
                var user = await _userService.GetUserByEmail(model.Email);

                await _foreverNoteAuthenticationService.SignIn(user, model.RememberMe);

                //redirect to / aka HOME
                return RedirectToAction("Index", "Home");
            }

            // If bad / incorrect / NOT Successful, then display the generic "you shall not pass" message
            model.LoginSuccess = false;
            model.ErrorMessage = "Bad Username / Password;<br/>please try again.";

            return View("Index", model);
        }

        [HttpGet("Logout")]
        //[Route("Login/Logout")]
        public async Task<IActionResult> Logout()
        {
            await _foreverNoteAuthenticationService.SignOut();

            return RedirectToAction(nameof(Index));
        }
    }
}
