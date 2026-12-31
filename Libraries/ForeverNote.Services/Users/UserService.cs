using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using ForeverNote.Core;
using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Users;

namespace ForeverNote.Services.Users
{
    /// <summary>
    /// User service
    /// </summary>
    public class UserService : IUserService
    {
        #region Fields

        private readonly IRepository<User> _userRepository;

        #endregion

        #region Ctor

        public UserService(
            IRepository<User> userRepository
        )
        {
            _userRepository = userRepository;
        }

        #endregion

        #region Users

        /// <summary>
        /// Gets all users
        /// </summary>
        /// <param name="createdFromUtc">Created date from (UTC); null to load all records</param>
        /// <param name="createdToUtc">Created date to (UTC); null to load all records</param>
        /// <param name="affiliateId">Affiliate identifier</param>
        /// <param name="vendorId">Vendor identifier</param>
        /// <param name="storeId">Store identifier</param>
        /// <param name="ownerId">Owner identifier</param>
        /// <param name="salesEmployeeId">Sales employee identifier</param>
        /// <param name="userGroupIds">A list of user group identifiers to filter by (at least one match); pass null or empty list in order to load all users; </param>
        /// <param name="userTagIds">user tags ids</param>
        /// <param name="email">Email; null to load all users</param>
        /// <param name="username">Username; null to load all users</param>
        /// <param name="firstName">First name; null to load all users</param>
        /// <param name="lastName">Last name; null to load all users</param>
        /// <param name="company">Company; null to load all users</param>
        /// <param name="phone">Phone; null to load all users</param>
        /// <param name="zipPostalCode">Phone; null to load all users</param>
        /// <param name="loadOnlyWithShoppingCart">Value indicating whether to load users only with shopping cart</param>
        /// <param name="sct">Value indicating what shopping cart type to filter; used when 'loadOnlyWithShoppingCart' param is 'true'</param>
        /// <param name="pageIndex">Page index</param>
        /// <param name="pageSize">Page size</param>
        /// <param name="orderBySelector">order by selector</param>
        /// <returns>Users</returns>
        public virtual async Task<IPagedList<User>> GetAllUsers(DateTime? createdFromUtc = null,
            DateTime? createdToUtc = null, string affiliateId = "", string vendorId = "", string storeId = "", string ownerId = "",
            string salesEmployeeId = "", string[] userGroupIds = null, string[] userTagIds = null, string email = null, string username = null,
            string firstName = null, string lastName = null,
            string company = null, string phone = null, string zipPostalCode = null,
            bool loadOnlyWithShoppingCart = false,
            int pageIndex = 0, int pageSize = 2147483647, Expression<Func<User, object>> orderBySelector = null
        )
        {
            throw new NotImplementedException();
        }       

        /// <summary>
        /// Gets online users
        /// </summary>
        /// <param name="lastActivityFromUtc">User last activity date (from)</param>
        /// <param name="userGroupIds">A list of user group identifiers to filter by (at least one match); pass null or empty list in order to load all users; </param>
        /// <param name="storeId">Store ident</param>
        /// <param name="salesEmployeeId">Sales employee ident</param>
        /// <param name="pageIndex">Page index</param>
        /// <param name="pageSize">Page size</param>

        /// <returns>Users</returns>
        public virtual async Task<IPagedList<User>> GetOnlineUsers(DateTime lastActivityFromUtc,
            string[] userGroupIds, string storeId = "", string salesEmployeeId = "", int pageIndex = 0, int pageSize = int.MaxValue)
        {
            var query = from p in _userRepository.Table
                        select p;

            query = query.Where(c => lastActivityFromUtc <= c.LastActivityDateUtc);
            query = query.Where(c => !c.Deleted);

            query = query.OrderByDescending(c => c.LastActivityDateUtc);
            return await PagedList<User>.Create(query, pageIndex, pageSize);
        }

        /// <summary>
        /// Gets count online users
        /// </summary>
        /// <param name="lastActivityFromUtc">User last activity date (from)</param>
        /// <param name="storeId">Store ident</param>
        /// <param name="salesEmployeeId">Sales employee ident</param>
        /// <returns>Int</returns>
        public virtual async Task<int> GetCountOnlineShoppingCart(DateTime lastActivityFromUtc, string storeId = "", string salesEmployeeId = "")
        {
            var query = from p in _userRepository.Table
                        select p;

            query = query.Where(c => c.Active);

            return await Task.FromResult(query.Count());
        }

        /// <summary>
        /// Gets a user
        /// </summary>
        /// <param name="userId">User identifier</param>
        /// <returns>A user</returns>
        public virtual Task<User> GetUserById(string userId)
        {
            return string.IsNullOrWhiteSpace(userId) ? Task.FromResult<User>(null) : _userRepository.GetByIdAsync(userId);
        }

        /// <summary>
        /// Get users by identifiers
        /// </summary>
        /// <param name="userIds">User identifiers</param>
        /// <returns>Users</returns>
        public virtual async Task<IList<User>> GetUsersByIds(string[] userIds)
        {
            if (userIds == null || userIds.Length == 0)
                return new List<User>();

            var query = from c in _userRepository.Table
                        where userIds.Contains(c.Id)
                        select c;
            var users = query.ToList();
            //sort by passed identifiers
            var sortedUsers = userIds.Select(id => users.Find(x => x.Id == id)).Where(user => user != null).ToList();
            return await Task.FromResult(sortedUsers);
        }

        /// <summary>
        /// Gets a user by GUID
        /// </summary>
        /// <param name="userGuid">User GUID</param>
        /// <returns>A user</returns>
        public virtual async Task<User> GetUserByGuid(Guid userGuid)
        {
            return await Task.FromResult(_userRepository.Table.FirstOrDefault(x => x.UserGuid == userGuid));
        }

        /// <summary>
        /// Get user by email
        /// </summary>
        /// <param name="email">Email</param>
        /// <returns>User</returns>
        public virtual async Task<User> GetUserByEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
                return null;

            return await Task.FromResult(_userRepository.Table.FirstOrDefault(x => x.Email == email.ToLowerInvariant()));
        }

        /// <summary>
        /// Get user by system name
        /// </summary>
        /// <param name="systemName">System name</param>
        /// <returns>User</returns>
        public virtual async Task<User> GetUserBySystemName(string systemName)
        {
            if (string.IsNullOrWhiteSpace(systemName))
                return null;

            return await Task.FromResult(_userRepository.Table.FirstOrDefault(x => x.SystemName == systemName));
        }

        /// <summary>
        /// Get user by username
        /// </summary>
        /// <param name="username">Username</param>
        /// <returns>User</returns>
        public virtual async Task<User> GetUserByUsername(string username)
        {
            if (string.IsNullOrWhiteSpace(username))
                return null;

            return await Task.FromResult(_userRepository.Table.FirstOrDefault(x => x.Username == username.ToLowerInvariant()));
        }

        /// <summary>
        /// Insert a user
        /// </summary>
        /// <param name="user">User</param>
        public virtual async Task InsertUser(User user)
        {
            if (user == null)
                throw new ArgumentNullException(nameof(user));

            if (!string.IsNullOrEmpty(user.Email))
                user.Email = user.Email.ToLowerInvariant();

            if (!string.IsNullOrEmpty(user.Username))
                user.Username = user.Username.ToLowerInvariant();

            if (user.LastActivityDateUtc == default)
                user.LastActivityDateUtc = DateTime.UtcNow;

            _ = await _userRepository.InsertAsync(user);
        }

        /// <summary>
        /// Updates the user field
        /// </summary>
        /// <param name="user">User</param>
        /// <param name="expression">expression</param>
        /// <param name="value">value</param>
        public virtual async Task UpdateGenericAttribute<T>(User user,
            Expression<Func<User, T>> expression, T value)
        {
            if (user == null)
                throw new ArgumentNullException(nameof(user));

            await UpdateGenericAttribute(user.Id, expression, value);

        }

        /// <summary>
        /// Updates the user field
        /// </summary>
        /// <param name="userId">User ident</param>
        /// <param name="expression">Expression</param>
        /// <param name="value">value</param>
        public virtual async Task UpdateGenericAttribute<T>(string userId,
            Expression<Func<User, T>> expression, T value)
        {
            if (string.IsNullOrEmpty(userId))
                throw new ArgumentNullException(nameof(userId));

            await _userRepository.UpdateField(userId, expression, value);

        }
        /// <summary>
        /// Updates the user
        /// </summary>
        /// <param name="user">User</param>
        public virtual async Task UpdateUser(User user)
        {
            if (user == null)
                throw new ArgumentNullException(nameof(user));

            if (user.IsSystemAccount)
                throw new ForeverNoteException($"System user account ({(string.IsNullOrEmpty(user.SystemName) ? user.Email : user.SystemName)}) could not be updated");

            var update = UpdateBuilder<User>.Create()
                .Set(x => x.Email, string.IsNullOrEmpty(user.Email) ? "" : user.Email.ToLowerInvariant())
                .Set(x => x.PasswordFormatId, user.PasswordFormatId)
                .Set(x => x.PasswordSalt, user.PasswordSalt)
                .Set(x => x.Active, user.Active)
                ////.Set(x => x.StoreId, user.StoreId)
                .Set(x => x.Password, user.Password)
                .Set(x => x.PasswordChangeDateUtc, user.PasswordChangeDateUtc)
                .Set(x => x.Username, string.IsNullOrEmpty(user.Username) ? "" : user.Username.ToLowerInvariant())
                .Set(x => x.Deleted, user.Deleted);

            await _userRepository.UpdateOneAsync(x => x.Id == user.Id, update);
        }

        /// <summary>
        /// Delete a user
        /// </summary>
        /// <param name="user">User</param>
        /// <param name="hard">Hard delete from database</param>
        public virtual async Task DeleteUser(User user, bool hard = false)
        {
            if (user == null)
                throw new ArgumentNullException(nameof(user));

            if (user.IsSystemAccount)
                throw new ForeverNoteException($"System user account ({(string.IsNullOrEmpty(user.SystemName) ? user.Email : user.SystemName)}) could not be deleted");

            user.Deleted = true;
            user.Email = $"DELETED_@{DateTime.UtcNow.Ticks}.COM";
            user.Username = user.Email;

            //////delete address
            ////user.Addresses.Clear();
            ////user.BillingAddress = null;
            ////user.ShippingAddress = null;
            //delete user fields
            user.GenericAttributes.Clear();
            //////delete shopping cart
            ////user.ShoppingCartItems.Clear();
            //////delete user groups
            ////user.Groups.Clear();
            //clear user tags
            user.UserTags.Clear();
            //update user
            _ = await _userRepository.UpdateAsync(user);

            if (hard)
                _ = await _userRepository.DeleteAsync(user);
        }

        /// <summary>
        /// Updates the user - last activity date
        /// </summary>
        /// <param name="user">User</param>
        public virtual async Task UpdateUserLastLoginDate(User user)
        {
            if (user == null)
                throw new ArgumentNullException(nameof(user));

            var update = UpdateBuilder<User>.Create()
                .Set(x => x.LastLoginDateUtc, user.LastLoginDateUtc)
                .Set(x => x.FailedLoginAttempts, user.FailedLoginAttempts)
                .Set(x => x.CannotLoginUntilDateUtc, user.CannotLoginUntilDateUtc);

            await _userRepository.UpdateOneAsync(x => x.Id == user.Id, update);

        }

        /// <summary>
        /// Remembers that the account is in use, so it isn't deleted for being inactive
        /// </summary>
        public virtual async Task UpdateLastActivity(User user)
        {
            // Not for every request
            var now = DateTime.UtcNow;
            if (user.InactivityEmailedOnUtc == null && user.InactivityDeleteOnUtc == null && now - user.LastActivityDateUtc < TimeSpan.FromHours(1))
                return;

            await _userRepository.UpdateOneAsync(x => x.Id == user.Id, SetActivity(UpdateBuilder<User>.Create(), now));
        }

        private static UpdateBuilder<User> SetActivity(UpdateBuilder<User> update, DateTime now)
        {
            return update.Set(x => x.LastActivityDateUtc, now).Set(x => x.InactivityEmailedOnUtc, null).Set(x => x.InactivityDeleteOnUtc, null);
        }

        public virtual async Task UpdateUserInAdminPanel(User user)
        {
            if (user == null)
                throw new ArgumentNullException(nameof(user));

            if (user.IsSystemAccount)
                throw new ForeverNoteException($"System user account ({(string.IsNullOrEmpty(user.SystemName) ? user.Email : user.SystemName)}) could not be updated");

            var update = UpdateBuilder<User>.Create()
                .Set(x => x.Active, user.Active)
                ////.Set(x => x.AdminComment, user.AdminComment)
                ////.Set(x => x.AffiliateId, user.AffiliateId)
                .Set(x => x.Active, user.Active)
                .Set(x => x.Email, string.IsNullOrEmpty(user.Email) ? "" : user.Email.ToLowerInvariant())
                ////.Set(x => x.IsTaxExempt, user.IsTaxExempt)
                .Set(x => x.Password, user.Password)
                .Set(x => x.Username, string.IsNullOrEmpty(user.Username) ? "" : user.Username.ToLowerInvariant())
                ////.Set(x => x.Groups, user.Groups)
                ////.Set(x => x.Addresses, user.Addresses)
                ////.Set(x => x.FreeShipping, user.FreeShipping)
                ////.Set(x => x.VendorId, user.VendorId)
                ////.Set(x => x.SeId, user.SeId)
                ////.Set(x => x.OwnerId, user.OwnerId)
                ////.Set(x => x.StaffStoreId, user.StaffStoreId)
                ////.Set(x => x.Attributes, user.Attributes)
                ;

            await _userRepository.UpdateOneAsync(x => x.Id == user.Id, update);
        }

        public virtual async Task UpdateActive(User user)
        {
            if (user == null)
                throw new ArgumentNullException(nameof(user));

            var update = UpdateBuilder<User>.Create()
                .Set(x => x.Active, user.Active)
                ////.Set(x => x.StoreId, user.StoreId)
                ;
            // They couldn't use it while it was off
            if (user.Active)
                update = SetActivity(update, DateTime.UtcNow);

            await _userRepository.UpdateOneAsync(x => x.Id == user.Id, update);
        }

        #endregion
    }
}