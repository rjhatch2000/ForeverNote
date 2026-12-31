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
        private readonly AccountDeletion _accountDeletion;

        public AccountController(
            IForeverNoteAuthenticationService authenticationService,
            IUserManagerService userManagerService,
            IUserService userService,
            UserSettings userSettings,
            AccountDeletion accountDeletion
        )
        {
            _authenticationService = authenticationService;
            _userManagerService = userManagerService;
            _userService = userService;
            _userSettings = userSettings;
            _accountDeletion = accountDeletion;
        }

        private const string WRONG_PASSWORD = "This is not the current password. Too many wrong passwords block it for a few minutes.";

        //counts wrong passwords just like the login page
        private async Task<bool> IsPassword(User user, string password)
        {
            return await _userManagerService.LoginUser(_userSettings.UsernamesEnabled ? user.Username : user.Email, password) == UserLoginResults.Successful;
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

            if (!await IsPassword(user, model.CurrentPassword))
            {
                ModelState.AddModelError(nameof(model.CurrentPassword), WRONG_PASSWORD);
                return View(model);
            }

            await _userManagerService.ChangePassword(new ChangePasswordRequest(user.Email, model.NewPassword));

            //the change ends all logins, so renew this one
            var isPersistent = (await HttpContext.AuthenticateAsync()).Properties?.IsPersistent ?? false;
            await _authenticationService.SignIn(await _userService.GetUserByEmail(user.Email), isPersistent);

            TempData["PasswordChanged"] = true;
            return RedirectToAction(nameof(ChangePassword));
        }

        [HttpGet]
        public async Task<IActionResult> Delete()
        {
            return await _authenticationService.GetAuthenticatedUser() is { } user ? await ShowDelete(user) : RedirectToAction("Index", "Login");
        }

        private async Task<IActionResult> ShowDelete(User user)
        {
            ViewData["IsOnlyAdministrator"] = await _accountDeletion.IsOnlyAdministrator(user);
            return View(nameof(Delete), new DeleteAccountViewModel());
        }

        /// <summary>
        /// Deletes the own account with everything in it
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> Delete(DeleteAccountViewModel model)
        {
            if (await _authenticationService.GetAuthenticatedUser() is not { } user)
                return RedirectToAction("Index", "Login");

            if (ModelState.IsValid && !await IsPassword(user, model.Password))
                ModelState.AddModelError(nameof(model.Password), WRONG_PASSWORD);
            if (ModelState.IsValid && await _accountDeletion.DeleteOwn(user) is { } error)
                ModelState.AddModelError("", error);
            if (!ModelState.IsValid)
                return await ShowDelete(user);

            await _authenticationService.SignOut();
            TempData["AccountDeleted"] = true;
            return RedirectToAction("Index", "Login");
        }
    }
}
