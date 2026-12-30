using ForeverNote.Core;
using ForeverNote.Core.Data;
using ForeverNote.Core.Data.Postgres;
using ForeverNote.Core.Domain;
using ForeverNote.Core.Domain.Media;
using ForeverNote.Core.Domain.Notebooks;
using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Domain.Projects;
using ForeverNote.Core.Domain.Users;
using ForeverNote.Core.Infrastructure.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ForeverNote.Services.Migrations.Migrations
{
    /// <summary>
    /// From before there could be more than one user: everything belongs to the account that is there, which becomes the administrator
    /// </summary>
    public class _20261229_AssignOwners : IMigration
    {
        // After the one that makes the first account
        public int Priority => 1;

        public DbVersion Version => new(1, 1);

        public Guid Identity => new("3D1F0B52-7C1E-4B53-9D0B-6A2B0C5E8F47");

        public string Name => "Give everything an owner";

        public bool UpgradeProcess(IDatabaseContext database, IServiceProvider serviceProvider)
        {
            var context = serviceProvider.GetRequiredService<ForeverNoteDbContext>();
            using var transaction = context.Database.BeginTransaction();

            var users = context.Set<User>().AsNoTracking().Where(x => !x.Deleted && !x.IsSystemAccount);
            var adminId = users.OrderByDescending(x => x.RoleIds.Contains(Role.ADMINISTRATOR_ID)).ThenByDescending(x => x.Active).ThenBy(x => x.CreatedOnUtc).ThenBy(x => x.Id).Select(x => x.Id).FirstOrDefault()
                ?? throw new InvalidOperationException("There is no account that the notes can belong to.");
            _ = context.Set<User>().Where(x => x.Id == adminId && !x.RoleIds.Contains(Role.ADMINISTRATOR_ID))
                .ExecuteUpdate(s => s.SetProperty(x => x.RoleIds, new List<string> { Role.ADMINISTRATOR_ID }));

            void Assign<T>() where T : BaseEntity, IUserOwned =>
                context.Set<T>().IgnoreQueryFilters().Where(x => x.UserId == "").ExecuteUpdate(s => s.SetProperty(x => x.UserId, adminId));

            Assign<Notebook>();
            Assign<Note>();
            Assign<NoteFile>();
            Assign<NoteRecording>();
            Assign<NoteAlert>();
            Assign<Picture>();
            Assign<Project>();
            Assign<ProjectTask>();
            Assign<TaskCompletion>();
            Assign<Hat>();
            Assign<BingoCard>();

            transaction.Commit();
            return true;
        }
    }
}
