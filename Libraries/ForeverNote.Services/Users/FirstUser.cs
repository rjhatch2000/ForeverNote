using ForeverNote.Core.Domain.Users;

namespace ForeverNote.Services.Users
{
    /// <summary>
    /// The account that a new database starts with
    /// </summary>
    public static class FirstUser
    {
        public static User Create(string email, string password)
        {
            var user = new User
            {
                Active = true,
                RoleIds = [Role.ADMINISTRATOR_ID],
                Deleted = false,
                Email = email.Trim().ToLowerInvariant(),
                FirstName = "Admin",
                LastName = "User",
                Username = "admin",
            };
            UserPasswordHasher.SetPassword(user, password);
            return user;
        }
    }
}
