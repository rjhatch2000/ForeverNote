using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Users;
using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Authentication;
using ForeverNote.Services.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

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
        private readonly PasswordResetLinks _passwordResetLinks;
        private readonly UserSettings _userSettings;

        public LoginController(
            IForeverNoteAuthenticationService foreverNoteAuthenticationService,
            IUserManagerService userManagerService,
            IUserService userService,
            IRepository<User> userRepository,
            PasswordResetCode passwordResetCode,
            PasswordResetLinks passwordResetLinks,
            UserSettings userSettings
        )
        {
            _foreverNoteAuthenticationService = foreverNoteAuthenticationService;
            _userManagerService = userManagerService;
            _userService = userService;
            _userRepository = userRepository;
            _passwordResetCode = passwordResetCode;
            _passwordResetLinks = passwordResetLinks;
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
        /// Emails a link. The answer is the same for every address, so it doesn't tell who has an account.
        /// </summary>
        [HttpPost]
        public IActionResult SendResetLink(string? email)
        {
            if (!_passwordResetLinks.IsAvailable)
                return RedirectToAction(nameof(ForgotPassword));
            if (!new EmailAddressAttribute().IsValid(email?.Trim()) || string.IsNullOrWhiteSpace(email))
            {
                ModelState.AddModelError("email", "Enter an email address.");
                return View(nameof(ForgotPassword));
            }

            _passwordResetLinks.SendInBackground(email);
            return View("LinkMessage", "If there is an account with this email, it gets a link in a moment. If nothing arrives, look in the spam folder, or ask the administrator.");
        }

        /// <summary>
        /// The link in the email. Only opening it changes nothing: programs that check emails do that too.
        /// </summary>
        [HttpGet("reset-password/{code}")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> NewPassword(string code)
        {
            if (await _passwordResetLinks.Find(code) is not { } user)
                return ShowBadLink();
            ViewData["Email"] = user.Email;
            return View(new NewPasswordViewModel());
        }

        [HttpPost("reset-password/{code}")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> NewPassword(string code, NewPasswordViewModel model)
        {
            if (await _passwordResetLinks.Find(code) is not { } user)
                return ShowBadLink();
            if (ModelState.IsValid && await _passwordResetLinks.Use(code, model.NewPassword!) is { } error)
                ModelState.AddModelError("", error);
            if (!ModelState.IsValid)
            {
                ViewData["Email"] = user.Email;
                return View(model);
            }

            TempData["PasswordReset"] = true;
            return RedirectToAction(nameof(Index));
        }

        private ViewResult ShowBadLink()
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return View("LinkMessage", "This link doesn't work anymore.");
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
