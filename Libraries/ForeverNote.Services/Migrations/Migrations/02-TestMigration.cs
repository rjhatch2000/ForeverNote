using ForeverNote.Core.Data;
using ForeverNote.Core.Infrastructure.Migrations;
using System;

namespace ForeverNote.Services.Migrations.Migrations
{
    public class _02_TestMigration : IMigration
    {
        public int Priority => 0;

        public DbVersion Version => new DbVersion(1, 1);

        public Guid Identity => new("A62EE8D6-5B6A-48B8-A9A2-8D0F1FB912BE");

        public string Name => "test migration to make sure it runs... ONCE";

        public bool UpgradeProcess(IDatabaseContext database, IServiceProvider serviceProvider)
        {
            var pdq = "xyz";

            return true;
        }
    }
}
