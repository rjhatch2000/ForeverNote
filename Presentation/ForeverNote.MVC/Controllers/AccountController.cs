using ForeverNote.Core.Domain.Users;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Authentication;
using ForeverNote.Services.Users;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    [Authorize]
    public class AccountController : Controller
    {
        private readonly IForeverNoteAuthenticationService _authenticationService;
        private readonly IUserManagerService _userManagerService;
        private readonly IUserService _userService;
        private readonly UserSettings _userSettings;

        public AccountController(
            IForeverNoteAuthenticationService authenticationService,
            IUserManagerService userManagerService,
            IUserService userService,
            UserSettings userSettings
        )
        {
            _authenticationService = authenticationService;
            _userManagerService = userManagerService;
            _userService = userService;
            _userSettings = userSettings;
        }

        public IActionResult ChangePassword()
        {
            return View(new ChangePasswordViewModel());
        }

        [HttpPost]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            if (model.NewPassword.Length < _userSettings.PasswordMinLength)
                ModelState.AddModelError(nameof(model.NewPassword), $"Use at least {_userSettings.PasswordMinLength} characters.");
            else if (model.NewPassword == model.CurrentPassword)
                ModelState.AddModelError(nameof(model.NewPassword), "The new password is the same as the current one.");
            if (!ModelState.IsValid)
                return View(model);

            var user = await _authenticationService.GetAuthenticatedUser();
            if (user == null)
                return RedirectToAction("Index", "Login");

            //counts wrong passwords just like the login page
            var result = await _userManagerService.LoginUser(
                _userSettings.UsernamesEnabled ? user.Username : user.Email, model.CurrentPassword);
            if (result != UserLoginResults.Successful)
            {
                ModelState.AddModelError(nameof(model.CurrentPassword),
                    "This is not the current password. Too many wrong passwords block it for a few minutes.");
                return View(model);
            }

            await _userManagerService.ChangePassword(new ChangePasswordRequest(user.Email, model.NewPassword));

            //the change ends all logins, so renew this one
            var isPersistent = (await HttpContext.AuthenticateAsync()).Properties?.IsPersistent ?? false;
            await _authenticationService.SignIn(await _userService.GetUserByEmail(user.Email), isPersistent);

            TempData["PasswordChanged"] = true;
            return RedirectToAction(nameof(ChangePassword));
        }
    }
}
