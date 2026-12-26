using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Logging;
using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Infrastructure.Migrations;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Linq;

namespace ForeverNote.Services.Migrations.Migrations
{
    public class _20230923_1125_RemoveTestBoolFromNote ////: IMigration
    {
        public int Priority => 0;

        public DbVersion Version => new DbVersion(1, 1);

        public Guid Identity => new("C3CFB57B-A1C8-4C8E-A8FF-7AD03416C4E7"); //[Guid("")]

        public string Name => "Removing 'TestBool' from any notes that have it...";

        public bool UpgradeProcess(IDatabaseContext database, IServiceProvider serviceProvider)
        {
            var repository = serviceProvider.GetRequiredService<IRepository<Note>>();

            //repository.Table.
            ////if (repository.Table.FirstOrDefault(x => x.Title == "MigrationNote1") == null)
            ////{
            ////    repository.Insert(
            ////        new Note {
            ////            Title = "MigrationNote1",
            ////            Body = "Migration Note",
                        
            ////        });
            ////}

            return true;
        }
    }
}
