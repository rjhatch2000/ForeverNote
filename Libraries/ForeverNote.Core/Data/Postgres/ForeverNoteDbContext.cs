using ForeverNote.Core.Domain;
using ForeverNote.Core.Domain.Common;
using ForeverNote.Core.Domain.Configuration;
using ForeverNote.Core.Domain.Localization;
using ForeverNote.Core.Domain.Logging;
using ForeverNote.Core.Domain.Media;
using ForeverNote.Core.Domain.Messages;
using ForeverNote.Core.Domain.Notebooks;
using ForeverNote.Core.Domain.Notes;
using ForeverNote.Core.Domain.Projects;
using ForeverNote.Core.Domain.Reports;
using ForeverNote.Core.Domain.Users;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ForeverNote.Core.Data.Postgres
{
    /// <summary>
    /// Every concrete <see cref="BaseEntity"/> in the Domain namespace gets its own table.
    /// Lists of strings are Postgres arrays; lists of objects are stored as jsonb.
    /// Everything that is <see cref="IUserOwned"/> can only be seen and changed by its owner.
    /// </summary>
    public class ForeverNoteDbContext : DbContext
    {
        private readonly ICurrentUser _currentUser;

        /// <param name="currentUser">Null for everything of everyone, like during an installation</param>
        public ForeverNoteDbContext(DbContextOptions<ForeverNoteDbContext> options, ICurrentUser currentUser = null) : base(options)
        {
            _currentUser = currentUser;
        }

        // Properties of the context: the query filters read them again for every query
        private bool IsRestricted => _currentUser?.IsRestricted == true;
        private string CurrentUserId => _currentUser?.Id;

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

                if (typeof(IUserOwned).IsAssignableFrom(type))
                    _ = _setOwner.MakeGenericMethod(type).Invoke(this, [modelBuilder]);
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
            _ = modelBuilder.Entity<User>().Property(x => x.RoleIds).IsRequired();
            _ = modelBuilder.Entity<Role>().Property(x => x.PermissionNames).IsRequired();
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
            _ = modelBuilder.Entity<Invitation>().HasIndex(x => x.CodeHash).IsUnique();
            _ = modelBuilder.Entity<Invitation>().HasIndex(x => new { x.InvitedByUserId, x.CreatedOnUtc });
            _ = modelBuilder.Entity<ApiKey>().HasIndex(x => x.KeyHash).IsUnique();
            _ = modelBuilder.Entity<Setting>().HasIndex(x => x.Name);
            _ = modelBuilder.Entity<TranslationResource>().HasIndex(x => new { x.LanguageId, x.Name });
            _ = modelBuilder.Entity<Log>().HasIndex(x => x.CreatedOnUtc);
            _ = modelBuilder.Entity<UsageCount>().HasIndex(x => new { x.Day, x.UserId }).IsUnique();
            _ = modelBuilder.Entity<UsageCount>().HasIndex(x => new { x.UserId, x.Day });
            _ = modelBuilder.Entity<AccessLogEntry>().HasIndex(x => x.CreatedOnUtc);
            _ = modelBuilder.Entity<ActivityLog>().HasIndex(x => x.CreatedOnUtc);

            //snake_case, so names need no quoting in psql
            foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(t => t.GetProperties()))
                property.SetColumnName(ToSnakeCase(property.Name));
        }

        #region Owners

        private static readonly MethodInfo _setOwner = typeof(ForeverNoteDbContext).GetMethod(nameof(SetOwner), BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly MethodInfo _getOwnersOf = typeof(ForeverNoteDbContext).GetMethod(nameof(GetOwnersOf), BindingFlags.NonPublic | BindingFlags.Instance);

        private void SetOwner<T>(ModelBuilder modelBuilder) where T : BaseEntity, IUserOwned
        {
            var entity = modelBuilder.Entity<T>();
            _ = entity.HasQueryFilter(x => !IsRestricted || x.UserId == CurrentUserId);
            // Every update has it in its condition, so it can't reach a row of someone else
            _ = entity.Property(x => x.UserId).IsRequired().IsConcurrencyToken();
            _ = entity.HasIndex(x => x.UserId);
        }

        /// <summary>
        /// Whose these are, of all users. See <see cref="OwnedIds"/>.
        /// </summary>
        internal IQueryable<OwnedId> GetOwners(IReadOnlyCollection<string> ids)
        {
            return Model.GetEntityTypes().Select(x => x.ClrType).Where(typeof(IUserOwned).IsAssignableFrom)
                .Select(x => (IQueryable<OwnedId>)_getOwnersOf.MakeGenericMethod(x).Invoke(this, [ids]))
                .Aggregate(Queryable.Concat);
        }

        private IQueryable<OwnedId> GetOwnersOf<T>(IReadOnlyCollection<string> ids) where T : BaseEntity, IUserOwned
        {
            return Set<T>().IgnoreQueryFilters().Where(x => ids.Contains(x.Id)).Select(x => new OwnedId { Id = x.Id, UserId = x.UserId });
        }

        /// <summary>
        /// Gives new rows their owner, and makes sure that the others keep theirs
        /// </summary>
        private void SetOwners()
        {
            foreach (var entry in ChangeTracker.Entries<IUserOwned>().Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
            {
                var userId = entry.Property(x => x.UserId);
                if (IsRestricted)
                {
                    // An entity can come from a form or a program, so what it says about its owner doesn't count
                    userId.CurrentValue = CurrentUserId ?? throw new NotOwnerException();
                    userId.OriginalValue = CurrentUserId;
                }
                else if (string.IsNullOrEmpty(userId.CurrentValue))
                {
                    throw new InvalidOperationException($"This {entry.Metadata.ClrType.Name} has no owner.");
                }
                if (entry.State == EntityState.Modified)
                    userId.IsModified = false;
            }
        }

        /// <summary>
        /// Remembers since when something is in the trash, however it got there
        /// </summary>
        private void SetDeletedOn()
        {
            foreach (var entry in ChangeTracker.Entries<ITrashable>().Where(x => x.State is EntityState.Added or EntityState.Modified))
            {
                var deletedOn = entry.Property(x => x.DeletedOnUtc);
                deletedOn.CurrentValue = entry.Entity.IsDeleted ? deletedOn.CurrentValue ?? DateTime.UtcNow : null;
            }
        }

        // The rows that weren't there to update: gone, or of someone else
        private IReadOnlyCollection<string> GetMissedIds(DbUpdateConcurrencyException exception)
        {
            return IsRestricted ? exception.Entries.Where(x => x.Entity is IUserOwned).Select(x => ((BaseEntity)x.Entity).Id).ToList() : [];
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            SetOwners();
            SetDeletedOn();
            if (IsRestricted && LimitCheck.IsNeeded(this) && LimitCheck.Create(this, CurrentUserId, default).GetAwaiter().GetResult() is { } check)
                return SaveWithin(check, acceptAllChangesOnSuccess, default).GetAwaiter().GetResult();
            try
            {
                return base.SaveChanges(acceptAllChangesOnSuccess);
            }
            catch (DbUpdateConcurrencyException exception) when (GetMissedIds(exception) is { Count: > 0 } ids)
            {
                if (GetOwners(ids).Any(x => x.UserId != CurrentUserId))
                    throw new NotOwnerException(exception);
                throw;
            }
        }

        public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            SetOwners();
            SetDeletedOn();
            if (IsRestricted && LimitCheck.IsNeeded(this) && await LimitCheck.Create(this, CurrentUserId, cancellationToken) is { } check)
                return await SaveWithin(check, acceptAllChangesOnSuccess, cancellationToken);
            return await Save(acceptAllChangesOnSuccess, cancellationToken);
        }

        /// <summary>
        /// Saves it, or nothing at all when that goes over a limit of the user. What the app does by itself has no limits.
        /// </summary>
        /// <exception cref="LimitException"></exception>
        private async Task<int> SaveWithin(LimitCheck check, bool acceptAllChangesOnSuccess, CancellationToken cancellationToken)
        {
            // An import has one for everything, and undoes it itself
            await using var transaction = Database.CurrentTransaction == null ? await Database.BeginTransactionAsync(cancellationToken) : null;
            await check.Start(cancellationToken);
            var count = await Save(acceptAllChangesOnSuccess, cancellationToken);
            await check.Finish(cancellationToken);
            if (transaction != null)
                await transaction.CommitAsync(cancellationToken);
            return count;
        }

        private async Task<int> Save(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken)
        {
            try
            {
                return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            }
            catch (DbUpdateConcurrencyException exception) when (GetMissedIds(exception) is { Count: > 0 } ids)
            {
                if (await GetOwners(ids).AnyAsync(x => x.UserId != CurrentUserId, cancellationToken))
                    throw new NotOwnerException(exception);
                throw;
            }
        }

        #endregion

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
