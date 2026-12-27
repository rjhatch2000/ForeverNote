using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Users;
using ForeverNote.Core.Infrastructure.Migrations;
using ForeverNote.Services.Users;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Security.Cryptography;

namespace ForeverNote.Services.Migrations.Migrations
{
    public class _20240205_1830_CreateCustomerIfNotExist : IMigration
    {
        public int Priority => 0;

        public DbVersion Version => new DbVersion(1, 1);
        
        public Guid Identity => new("EEB25BA6-1CEA-4CDF-86A9-61B93BF76640"); //[Guid("")]

        public string Name => "Create a default customer if none exist";

        public bool UpgradeProcess(IDatabaseContext database, IServiceProvider serviceProvider)
        {
            var repository = serviceProvider.GetRequiredService<IRepository<User>>();

            //repository.Table.
            if (repository.Table.Count() < 1)
            {
                //can be set with the environment variables Admin__Email and Admin__Password
                var configuration = serviceProvider.GetRequiredService<IConfiguration>();
                var email = configuration["Admin:Email"];
                var password = configuration["Admin:Password"];
                var generatePassword = string.IsNullOrWhiteSpace(password);
                if (generatePassword)
                    password = Convert.ToHexString(RandomNumberGenerator.GetBytes(10)).ToLowerInvariant();

                // Insert the user...
                var user = new User
                {
                    Active = true,
                    //CreatedOnUtc = DateTime.UtcNow, //TODO: Make sure this has a value...
                    Deleted = false,
                    Email = string.IsNullOrWhiteSpace(email) ? "admin@forevernote.com" : email.Trim().ToLowerInvariant(),
                    FirstName = "Admin",
                    LastName = "User",
                    //IsSystemAccount = true,
                    Username = "admin",
                };
                UserPasswordHasher.SetPassword(user, password);
                _ = repository.Insert(user);

                //the only time this password can be seen
                if (generatePassword)
                    serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("ForeverNote.Setup").LogWarning(
                        "Created the first user. Email: {Email} Password: {Password} - log in and change it",
                        user.Email, password);
            }

            return true;
        }
    }
}
