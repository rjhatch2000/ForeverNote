using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Users;
using ForeverNote.MVC.Factories;
using ForeverNote.MVC.Models;
using ForeverNote.Services.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForeverNote.MVC.Controllers
{
    /// <summary>
    /// The people who can sign in. Each has notes, notebooks, projects and so on that the others can't see.
    /// </summary>
    [Authorize]
    [AdministratorOnly]
    [Route("settings/accounts")]
    public class AccountsController : Controller
    {
        // One at a time, so two requests don't both add the same email
        private static readonly SemaphoreSlim _lock = new(1, 1);

        private readonly IRepository<User> _userRepository;
        private readonly IUserService _userService;
        private readonly IUserManagerService _userManagerService;
        private readonly UserSettings _userSettings;

        public AccountsController(IRepository<User> userRepository, IUserService userService, IUserManagerService userManagerService, UserSettings userSettings)
        {
            _userRepository = userRepository;
            _userService = userService;
            _userManagerService = userManagerService;
            _userSettings = userSettings;
        }

        private IList<User> GetUsers()
        {
            return _userRepository.Table.Where(x => !x.Deleted && !x.IsSystemAccount).OrderByDescending(x => x.IsAdmin).ThenBy(x => x.Email).ToList();
        }

        [HttpGet("")]
        public IActionResult Index() => View(new AccountsViewModel { Users = GetUsers() });

        [HttpPost("")]
        public async Task<IActionResult> Create(AccountsViewModel model)
        {
            if (ModelState.IsValid && GetPasswordError(model.Password) is { } error)
                ModelState.AddModelError(nameof(model.Password), error);

            await _lock.WaitAsync();
            try
            {
                var email = (model.Email ?? "").Trim().ToLowerInvariant();
                if (ModelState.IsValid && await _userService.GetUserByEmail(email) != null)
                    ModelState.AddModelError(nameof(model.Email), "There is already an account with this email.");
                if (!ModelState.IsValid)
                {
                    model.Users = GetUsers();
                    return View(nameof(Index), model);
                }

                var user = new User { Active = true, Email = email, Username = email };
                UserPasswordHasher.SetPassword(user, model.Password);
                await _userService.InsertUser(user);
                TempData["AccountMessage"] = $"{email} can sign in now.";
            }
            finally
            {
                _ = _lock.Release();
            }
            return RedirectToAction(nameof(Index));
        }

        private string? GetPasswordError(string? password)
        {
            return (password ?? "").Length < _userSettings.PasswordMinLength ? $"Use at least {_userSettings.PasswordMinLength} characters." : null;
        }

        /// <summary>
        /// Switched off, all logins and keys of the user stop working at once. Nothing is deleted.
        /// </summary>
        [HttpPost("active")]
        public async Task<IActionResult> SetActive(string id, bool isActive)
        {
            if (await GetOther(id) is not { } user)
                return NotFound();

            user.Active = isActive;
            await _userService.UpdateActive(user);
            TempData["AccountMessage"] = isActive ? $"{user.Email} can sign in again." : $"{user.Email} can't sign in anymore. The notes are still there.";
            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// For someone who forgot it
        /// </summary>
        [HttpPost("password")]
        public async Task<IActionResult> SetPassword(string id, string? password)
        {
            if (await GetOther(id) is not { } user)
                return NotFound();

            if (GetPasswordError(password) is { } error)
            {
                TempData["AccountError"] = $"The password of {user.Email} wasn't changed. {error}";
                return RedirectToAction(nameof(Index));
            }

            await _userManagerService.ChangePassword(new ChangePasswordRequest(user.Email, password));
            // Wrong passwords may have blocked the login
            user = await _userService.GetUserById(id);
            user.FailedLoginAttempts = 0;
            user.CannotLoginUntilDateUtc = null;
            await _userService.UpdateUserLastLoginDate(user);
            TempData["AccountMessage"] = $"The password of {user.Email} was changed.";
            return RedirectToAction(nameof(Index));
        }

        // The administrator has pages for the own account, and couldn't come back after switching it off
        private async Task<User?> GetOther(string id)
        {
            return await _userService.GetUserById(id) is { IsAdmin: false, Deleted: false, IsSystemAccount: false } user ? user : null;
        }
    }
}
