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
        private readonly IRepository<User> _userRepository;
        private readonly IUserService _userService;
        private readonly IUserManagerService _userManagerService;
        private readonly AccountRegistration _registration;

        public AccountsController(IRepository<User> userRepository, IUserService userService, IUserManagerService userManagerService, AccountRegistration registration)
        {
            _userRepository = userRepository;
            _userService = userService;
            _userManagerService = userManagerService;
            _registration = registration;
        }

        private IList<User> GetUsers()
        {
            return _userRepository.Table.Where(x => !x.Deleted && !x.IsSystemAccount && (x.Active || x.ApprovalAskedOnUtc == null)).OrderByDescending(x => x.IsAdmin).ThenBy(x => x.Email).ToList();
        }

        [HttpGet("")]
        public IActionResult Index() => Show(new AccountsViewModel());

        private ViewResult Show(AccountsViewModel model, RegistrationSettings? registration = null)
        {
            model.Users = GetUsers();
            model.Waiting = _registration.GetWaiting();
            model.Registration = registration ?? _registration.Settings;
            return View(nameof(Index), model);
        }

        [HttpPost("")]
        public async Task<IActionResult> Create(AccountsViewModel model)
        {
            if (ModelState.IsValid && _registration.GetPasswordError(model.Password ?? "") is { } error)
                ModelState.AddModelError(nameof(model.Password), error);
            if (ModelState.IsValid && await _registration.Add(model.Email!, model.Password!) is { } problem)
                ModelState.AddModelError(nameof(model.Email), problem);
            if (!ModelState.IsValid)
                return Show(model);

            TempData["AccountMessage"] = $"{model.Email!.Trim()} can sign in now.";
            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// Changes who can register and invite
        /// </summary>
        [HttpPost("registration")]
        public async Task<IActionResult> SaveRegistration(RegistrationSettings settings)
        {
            // It says what is wrong itself
            ModelState.Clear();
            if (await _registration.Save(settings) is { } error)
            {
                ViewData["RegistrationError"] = error;
                return Show(new AccountsViewModel(), settings);
            }
            TempData["AccountMessage"] = "Saved.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost("approve")]
        public async Task<IActionResult> Approve(string id)
        {
            if (await _registration.Approve(id) is not { } user)
                return NotFound();
            TempData["AccountMessage"] = $"{user.Email} can sign in now.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost("decline")]
        public async Task<IActionResult> Decline(string id)
        {
            if (await _registration.Decline(id) is not { } user)
                return NotFound();
            TempData["AccountMessage"] = $"{user.Email} was declined.";
            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// Lets one user invite others
        /// </summary>
        [HttpPost("inviting")]
        public async Task<IActionResult> SetCanInvite(string id, bool canInvite)
        {
            if (await GetOther(id) is not { } user)
                return NotFound();
            await _userRepository.UpdateField(user.Id, x => x.CanInvite, canInvite);
            TempData["AccountMessage"] = canInvite ? $"{user.Email} can invite others now." : $"{user.Email} can't invite others anymore. Links that weren't used don't work anymore either.";
            return RedirectToAction(nameof(Index));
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

            if (_registration.GetPasswordError(password ?? "") is { } error)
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
            return await _userService.GetUserById(id) is { IsAdmin: false, Deleted: false, IsSystemAccount: false } user && (user.Active || user.ApprovalAskedOnUtc == null) ? user : null;
        }
    }
}
