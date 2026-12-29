using ForeverNote.Core.Domain.Common;
using ForeverNote.Core.Domain.Configuration;
using ForeverNote.Core.Domain.Localization;
using ForeverNote.Core.Domain.Logging;
using ForeverNote.Core.Domain.Media;
using ForeverNote.Core.Domain.Messages;
using ForeverNote.Core.Domain.Notebooks;
using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Domain.Projects;
using ForeverNote.Core.Domain.Users;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ForeverNote.Core.Data.Postgres
{
    /// <summary>
    /// Every concrete <see cref="BaseEntity"/> in the Domain namespace gets its own table.
    /// Lists of strings are Postgres arrays; lists of objects are stored as jsonb.
    /// </summary>
    public class ForeverNoteDbContext : DbContext
    {
        public ForeverNoteDbContext(DbContextOptions<ForeverNoteDbContext> options) : base(options)
        {
        }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            _ = configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var entityTypes = typeof(BaseEntity).Assembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && typeof(BaseEntity).IsAssignableFrom(t))
                //some view models derive from BaseEntity too
                .Where(t => t.Namespace.StartsWith("ForeverNote.Core.Domain") || t == typeof(MigrationDb))
                //only a view over the attributes of the other entities, see EfRepository.SetCollection
                .Where(t => t != typeof(GenericAttributeBaseEntity))
                .OrderBy(t => t.Name, StringComparer.Ordinal)
                .ToList();

            foreach (var type in entityTypes)
            {
                var entity = modelBuilder.Entity(type);
                _ = entity.ToTable(ToTableName(type.Name));
                _ = entity.HasKey(nameof(BaseEntity.Id));

                foreach (var property in type.GetProperties().Where(p => p.SetMethod != null && JsonColumn.IsObjectList(p.PropertyType)))
                    JsonColumn.Configure(entity.Property(property.PropertyType, property.Name));
            }

            _ = modelBuilder.Entity<StoredFile>().ToTable("stored_files");

            //these wrap another, stored property (e.g. PasswordFormat <-> PasswordFormatId)
            _ = modelBuilder.Entity<Note>().Ignore(x => x.IntervalUnitType).Ignore(x => x.RecurringCyclePeriod);
            _ = modelBuilder.Entity<User>().Ignore(x => x.PasswordFormat);
            _ = modelBuilder.Entity<UserHistoryPassword>().Ignore(x => x.PasswordFormat);
            _ = modelBuilder.Entity<UserAction>().Ignore(x => x.Condition).Ignore(x => x.ReactionType);
            _ = modelBuilder.Entity<UserReminder>().Ignore(x => x.Condition).Ignore(x => x.ReminderRule);
            _ = modelBuilder.Entity<UserReminderHistory>().Ignore(x => x.ReminderRule).Ignore(x => x.HistoryStatus);
            _ = modelBuilder.Entity<Log>().Ignore(x => x.LogLevel);
            _ = modelBuilder.Entity<MessageTemplate>().Ignore(x => x.DelayPeriod);
            _ = modelBuilder.Entity<QueuedEmail>().Ignore(x => x.Priority);
            //only linked in memory, by ParentId
            _ = modelBuilder.Entity<Project>().Ignore(x => x.Parent);
            //the content lives in stored_files
            _ = modelBuilder.Entity<Download>().Ignore(x => x.DownloadBinary);

            _ = modelBuilder.Entity<Note>().HasIndex(x => new { x.NotebookId, x.IsDeleted });
            _ = modelBuilder.Entity<Notebook>().HasIndex(x => new { x.ParentNotebookId, x.DisplayOrder });
            _ = modelBuilder.Entity<NoteRecording>().HasIndex(x => x.NoteId);
            _ = modelBuilder.Entity<NoteFile>().HasIndex(x => x.NoteId);
            _ = modelBuilder.Entity<NoteAlert>().HasIndex(x => x.NoteId);
            _ = modelBuilder.Entity<NoteAlert>().HasIndex(x => x.NextOnUtc);
            _ = modelBuilder.Entity<ProjectTask>().HasIndex(x => x.ProjectId);
            _ = modelBuilder.Entity<ProjectTask>().HasIndex(x => x.ReadyOnUtc);
            _ = modelBuilder.Entity<TaskCompletion>().HasIndex(x => x.TaskId);
            _ = modelBuilder.Entity<NoteTag>().HasIndex(x => x.Name);
            _ = modelBuilder.Entity<User>().HasIndex(x => x.Email);
            _ = modelBuilder.Entity<User>().HasIndex(x => x.UserGuid);
            _ = modelBuilder.Entity<UserHistoryPassword>().HasIndex(x => new { x.UserId, x.CreatedOnUtc });
            _ = modelBuilder.Entity<PasswordReset>().HasIndex(x => x.ExpiresOnUtc);
            _ = modelBuilder.Entity<ApiKey>().HasIndex(x => x.KeyHash).IsUnique();
            _ = modelBuilder.Entity<Setting>().HasIndex(x => x.Name);
            _ = modelBuilder.Entity<TranslationResource>().HasIndex(x => new { x.LanguageId, x.Name });
            _ = modelBuilder.Entity<Log>().HasIndex(x => x.CreatedOnUtc);
            _ = modelBuilder.Entity<ActivityLog>().HasIndex(x => x.CreatedOnUtc);

            //snake_case, so names need no quoting in psql
            foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(t => t.GetProperties()))
                property.SetColumnName(ToSnakeCase(property.Name));
        }

        private static string ToTableName(string name)
        {
            var snake = ToSnakeCase(name);
            //activity -> activities, but key -> keys
            return Regex.IsMatch(snake, "[^aeiou]y$") ? snake[..^1] + "ies" : snake + "s";
        }

        private static string ToSnakeCase(string name)
        {
            return Regex.Replace(name, "(?<=[a-z0-9])(?=[A-Z])", "_").ToLowerInvariant();
        }
    }
}
