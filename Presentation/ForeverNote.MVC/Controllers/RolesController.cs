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
    /// What users can do besides using their own notes
    /// </summary>
    [Authorize]
    [RequirePermission(Permission.ManageRoles)]
    [Route("settings/roles")]
    public class RolesController : Controller
    {
        private const string MESSAGE = "RoleMessage";

        private readonly RoleService _roleService;
        private readonly CurrentAccount _currentAccount;
        private readonly AccessLog _accessLog;
        private readonly IRepository<User> _userRepository;

        public RolesController(RoleService roleService, CurrentAccount currentAccount, AccessLog accessLog, IRepository<User> userRepository)
        {
            _roleService = roleService;
            _currentAccount = currentAccount;
            _accessLog = accessLog;
            _userRepository = userRepository;
        }

        private async Task<bool> CanChange(Role role) => !role.IsAdministrator && _roleService.CanGive(await _currentAccount.Get(), role);

        private static string GetText(Role role) => string.Join(", ", role.GetPermissions().Order().Select(PermissionTexts.GetName)) is { Length: > 0 } text ? text : "Nothing extra";

        private static string GetAllText(Role role) => GetText(role) + (LimitTexts.Describe(role) is { Length: > 0 } limits ? $" ({limits})" : "");

        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            var roles = _roleService.GetRoles();
            var counts = _userRepository.Table.Where(x => !x.Deleted && !x.IsSystemAccount).Select(x => x.RoleIds).ToList()
                .SelectMany(x => x).GroupBy(x => x).ToDictionary(x => x.Key, x => x.Count());
            var canChange = new HashSet<string>();
            foreach (var role in roles)
                if (await CanChange(role))
                    _ = canChange.Add(role.Id);
            return View(new RolesViewModel(roles, counts, canChange));
        }

        private async Task<ViewResult> Show(string? id, string name, IReadOnlySet<Permission> permissions, IReadOnlyDictionary<Limit, string?> limits, string? error = null)
        {
            var user = await _currentAccount.Get();
            return View("Edit", new RoleViewModel(id, name, permissions, _roleService.GetPermissions(user), limits, user.IsAdministrator, error));
        }

        private static Dictionary<Limit, string?> GetFields(Role? role) => LimitTexts.All.ToDictionary(x => x, x => role?.GetLimit(x)?.ToString(System.Globalization.CultureInfo.InvariantCulture));

        [HttpGet("new")]
        public async Task<IActionResult> New() => await Show(null, "", new HashSet<Permission>(), GetFields(null));

        [HttpGet("{id}")]
        public async Task<IActionResult> Edit(string id)
        {
            return await _roleService.GetRole(id) is { } role && await CanChange(role) ? await Show(id, role.Name, role.GetPermissions(), GetFields(role)) : RedirectToAction(nameof(Index));
        }

        [HttpPost("save")]
        public async Task<IActionResult> Save(string? id, string? name, Permission[] permissions, Limit[] noLimit)
        {
            var fields = LimitTexts.All.ToDictionary(x => x, x => noLimit.Contains(x) ? $"{Role.NO_LIMIT}" : Request.Form[$"max{x}"].ToString().Trim());
            // Something that isn't a number is refused, like one that is too small
            var limits = fields.ToDictionary(x => x.Key, x => x.Value == "" ? null
                : int.TryParse(x.Value, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out var number) && (number >= 0 || noLimit.Contains(x.Key)) ? number : (int?)int.MinValue);
            id = string.IsNullOrEmpty(id) ? null : id;
            var before = id == null ? null : await _roleService.GetRole(id);
            if (await _roleService.Save((await _currentAccount.Get()).Id, id, name, permissions, limits) is { } error)
                return await Show(id, before?.IsEveryone == true ? before.Name : name ?? "", permissions.ToHashSet(), fields.ToDictionary(x => x.Key, x => (string?)x.Value), error);

            var role = _roleService.GetRoles().First(x => id == null ? x.Name.Equals(name!.Trim(), StringComparison.OrdinalIgnoreCase) : x.Id == id);
            await _accessLog.Add(before == null ? "Made the role" : "Changed the role", role.Name,
                (before == null || before.Name == role.Name ? "" : $"It was called {before.Name}. ") + (before == null ? "" : $"Before: {GetAllText(before)}. Now: ") + GetAllText(role));
            TempData[MESSAGE] = $"{role.Name} was saved.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost("delete")]
        public async Task<IActionResult> Delete(string id)
        {
            if (await _roleService.Delete((await _currentAccount.Get()).Id, id) is not { } role)
                return NotFound();
            await _accessLog.Add("Deleted the role", role.Name, GetAllText(role));
            TempData[MESSAGE] = $"{role.Name} was deleted.";
            return RedirectToAction(nameof(Index));
        }
    }
}
