using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Users;
using ForeverNote.Core.Infrastructure.Migrations;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Linq;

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
                // Insert the user...
                var u = repository.Insert(
                    new User
                    {
                        Active = true,
                        //CreatedOnUtc = DateTime.UtcNow, //TODO: Make sure this has a value...
                        Deleted = false,
                        Email = "admin@forevernote.com",
                        FirstName = "Admin",
                        LastName = "User",
                        //IsSystemAccount = true,
                        Password = "foreverNote1",
                        PasswordFormat = PasswordFormat.Clear,
                        Username = "admin",
                    }
                );

                string s = "";
            }

            return true;
        }
    }
}
