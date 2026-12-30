using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Users;
using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Authentication;
using ForeverNote.Services.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    [AllowAnonymous]
    public class LoginController : Controller
    {
        private readonly IForeverNoteAuthenticationService _foreverNoteAuthenticationService;
        private readonly IUserManagerService _userManagerService;
        private readonly IUserService _userService;
        private readonly IRepository<User> _userRepository;
        private readonly PasswordResetCode _passwordResetCode;
        private readonly UserSettings _userSettings;

        public LoginController(
            IForeverNoteAuthenticationService foreverNoteAuthenticationService,
            IUserManagerService userManagerService,
            IUserService userService,
            IRepository<User> userRepository,
            PasswordResetCode passwordResetCode,
            UserSettings userSettings
        )
        {
            _foreverNoteAuthenticationService = foreverNoteAuthenticationService;
            _userManagerService = userManagerService;
            _userService = userService;
            _userRepository = userRepository;
            _passwordResetCode = passwordResetCode;
            _userSettings = userSettings;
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

            // If bad / incorrect / NOT Successful, then display the generic "you shall not pass" message.
            // The same text for every reason, so it doesn't tell which accounts exist.
            model.LoginSuccess = false;
            model.ErrorMessage = "Bad email / password; please try again. Too many wrong passwords block the login for a few minutes.";
            if (loginResults == UserLoginResults.WaitingForApproval)
                model.ErrorMessage = "The administrator hasn't approved your account yet.";

            return View("Index", model);
        }

        public IActionResult ForgotPassword()
        {
            return View();
        }

        /// <summary>
        /// Writes the code to a file, see <see cref="PasswordResetCode"/>
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> CreateResetCode()
        {
            await _passwordResetCode.Create(_userRepository.Table.Where(x => x.Active && !x.Deleted).Select(x => x.Email).ToList());

            return RedirectToAction(nameof(ResetPassword));
        }

        public IActionResult ResetPassword()
        {
            return View(new ResetPasswordViewModel());
        }

        [HttpPost]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            if (ModelState.IsValid && model.NewPassword.Length < _userSettings.PasswordMinLength)
                ModelState.AddModelError(nameof(model.NewPassword), $"Use at least {_userSettings.PasswordMinLength} characters.");
            if (!ModelState.IsValid)
                return View(model);

            // The code first: without it, nothing here tells which accounts exist
            var user = _passwordResetCode.IsValid(model.Code) ? await _userService.GetUserByEmail(model.Email.Trim()) : null;
            if (user is not { Active: true, Deleted: false } || !await _passwordResetCode.TryUse(model.Code, user.Id))
            {
                ModelState.AddModelError("", "The code or the email isn't right, or the code is too old.");
                return View(model);
            }

            // This also ends all logins
            await _userManagerService.ChangePassword(new ChangePasswordRequest(user.Email, model.NewPassword));

            // Wrong passwords may have blocked the login
            user = await _userService.GetUserByEmail(user.Email);
            user.FailedLoginAttempts = 0;
            user.CannotLoginUntilDateUtc = null;
            await _userService.UpdateUserLastLoginDate(user);

            TempData["PasswordReset"] = true;
            return RedirectToAction(nameof(Index));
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
