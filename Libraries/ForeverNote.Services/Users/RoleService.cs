using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Users;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ForeverNote.Services.Users
{
    /// <summary>
    /// The roles, and what users can do with them. Nobody can give or take what they can't do themselves, so a role is
    /// never a way to get more.
    /// </summary>
    public class RoleService
    {
        public const int MAX_LIMIT = 1_000_000_000;

        // One change at a time, so two of them can't both rely on what the other one takes away
        private static readonly SemaphoreSlim _lock = new(1, 1);

        private readonly IRepository<Role> _roleRepository;
        private readonly IRepository<User> _userRepository;
        // Read once for a page, and again for every change
        private List<Role> _roles;

        public RoleService(IRepository<Role> roleRepository, IRepository<User> userRepository)
        {
            _roleRepository = roleRepository;
            _userRepository = userRepository;
        }

        private List<Role> AllRoles => _roles ??= _roleRepository.Table.ToList();

        /// <summary>
        /// The two that are always there first
        /// </summary>
        public IList<Role> GetRoles()
        {
            return AllRoles
                .OrderByDescending(x => x.IsAdministrator).ThenByDescending(x => x.IsEveryone).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public Task<Role> GetRole(string id) => _roleRepository.GetByIdAsync(id);

        // Also of someone who can't sign in now
        private HashSet<Permission> GetPermissionsOfRoles(User user)
        {
            return AllRoles.Where(x => x.IsEveryone || user.RoleIds.Contains(x.Id)).SelectMany(x => x.GetPermissions()).ToHashSet();
        }

        /// <returns>None when the user is null, or can't sign in</returns>
        public IReadOnlySet<Permission> GetPermissions(User user)
        {
            return user is { Active: true, Deleted: false } ? GetPermissionsOfRoles(user) : new HashSet<Permission>();
        }

        public bool Can(User user, Permission permission) => GetPermissions(user).Contains(permission);

        /// <summary>
        /// Whether the user can do something to the account of someone else: not when that one can do more
        /// </summary>
        public bool CanManage(User user, User other)
        {
            return user.Id != other.Id && (user.IsAdministrator || !other.IsAdministrator) && GetPermissionsOfRoles(other).IsSubsetOf(GetPermissions(user));
        }

        /// <summary>
        /// Whether the user can give this role to others, take it from them, and change it
        /// </summary>
        public bool CanGive(User user, Role role)
        {
            return (user.IsAdministrator || !role.IsAdministrator) && role.GetPermissions().IsSubsetOf(GetPermissions(user));
        }

        // Within the lock
        private async Task<User> GetManager(string id)
        {
            _roles = null;
            return await _userRepository.GetByIdAsync(id) is { } user && Can(user, Permission.ManageRoles) ? user : throw new InvalidOperationException("This user can't manage roles.");
        }

        /// <param name="roleIds">The ones that the user can't give stay as they are</param>
        /// <returns>The names of all roles it has now, or null when the account can't be changed by this user</returns>
        public async Task<IList<string>> SetRoles(string userId, string otherId, IEnumerable<string> roleIds)
        {
            await _lock.WaitAsync();
            try
            {
                var user = await GetManager(userId);
                if (await _userRepository.GetByIdAsync(otherId) is not { Deleted: false, IsSystemAccount: false } other || !CanManage(user, other))
                    return null;

                var chosen = roleIds.ToHashSet();
                var roles = GetRoles().Where(x => !x.IsEveryone && (CanGive(user, x) ? chosen : other.RoleIds.ToHashSet()).Contains(x.Id)).ToList();
                await _userRepository.UpdateField(other.Id, x => x.RoleIds, roles.Select(x => x.Id).ToList());
                return roles.Select(x => x.Name).ToList();
            }
            finally
            {
                _roles = null;
                _ = _lock.Release();
            }
        }

        /// <param name="id">Null for a new one</param>
        /// <param name="limits">Only an administrator can change them. For the others they stay as they are.</param>
        /// <returns>What is wrong, or null when it is saved</returns>
        public async Task<string> Save(string userId, string id, string name, IEnumerable<Permission> permissions, IReadOnlyDictionary<Limit, int?> limits)
        {
            await _lock.WaitAsync();
            try
            {
                var user = await GetManager(userId);
                var role = id == null ? new Role() : await GetRole(id);
                if (role == null)
                    return "This role doesn't exist anymore.";
                if (role.IsAdministrator || !CanGive(user, role))
                    return "You can't change this role.";

                name = role.IsEveryone ? role.Name : (name ?? "").Replace("\0", "").Trim();
                if (name.Length is 0 or > Role.MAX_NAME_LENGTH)
                    return $"Enter a name of at most {Role.MAX_NAME_LENGTH} characters.";
                if (GetRoles().Any(x => x.Id != role.Id && x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                    return "There is already a role with this name.";

                role.Name = name;
                role.PermissionNames = permissions.Where(Enum.IsDefined).Distinct().Order().Select(x => x.ToString()).ToList();
                if (!CanGive(user, role))
                    return "You can only allow what you can do yourself.";
                if (user.IsAdministrator)
                {
                    if (limits.Values.Any(x => x is < Role.NO_LIMIT or > MAX_LIMIT))
                        return $"A limit is a whole number from 0 to {MAX_LIMIT:#,0}.";
                    foreach (var (limit, value) in limits)
                        role.SetLimit(limit, value);
                }

                role.UpdatedOnUtc = DateTime.UtcNow;
                _ = id == null ? await _roleRepository.InsertAsync(role) : await _roleRepository.UpdateAsync(role);
                return null;
            }
            finally
            {
                _roles = null;
                _ = _lock.Release();
            }
        }

        /// <summary>
        /// Also takes it from everyone who has it
        /// </summary>
        /// <returns>The role, or null when it can't be deleted by this user. With limits only an administrator can, because others would lose their limit.</returns>
        public async Task<Role> Delete(string userId, string id)
        {
            await _lock.WaitAsync();
            try
            {
                var user = await GetManager(userId);
                if (await GetRole(id) is not { IsAdministrator: false, IsEveryone: false } role || !CanGive(user, role) || role.HasLimits && !user.IsAdministrator)
                    return null;

                foreach (var other in _userRepository.Table.Where(x => x.RoleIds.Contains(id)).ToList())
                    await _userRepository.UpdateField(other.Id, x => x.RoleIds, other.RoleIds.Where(x => x != id).ToList());
                _ = await _roleRepository.DeleteAsync(role);
                return role;
            }
            finally
            {
                _roles = null;
                _ = _lock.Release();
            }
        }
    }
}
