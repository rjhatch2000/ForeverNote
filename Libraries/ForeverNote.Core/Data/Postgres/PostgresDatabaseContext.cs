using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace ForeverNote.Core.Data.Postgres
{
    /// <summary>
    /// Tables and indexes are defined in <see cref="ForeverNoteDbContext"/> and created by EF Core migrations
    /// </summary>
    public class PostgresDatabaseContext : IDatabaseContext
    {
        private readonly ForeverNoteDbContext _context;

        public PostgresDatabaseContext(ForeverNoteDbContext context)
        {
            _context = context;
        }

        public bool InstallProcessCreateTable => false;
        public bool InstallProcessCreateIndex => false;

        public void SetConnection(string connectionString)
        {
            if (string.IsNullOrEmpty(connectionString))
                throw new ArgumentNullException(nameof(connectionString));

            _context.Database.SetConnectionString(connectionString);
        }

        public async Task<bool> DatabaseExist()
        {
            return await _context.Database.CanConnectAsync()
                && (await _context.Database.GetAppliedMigrationsAsync()).Any();
        }

        public void UpdateSchema()
        {
            _context.Database.Migrate();
        }

        public IQueryable<T> Table<T>(string collectionName)
        {
            throw new NotSupportedException($"Use IRepository<{typeof(T).Name}> instead.");
        }

        public Task CreateTable(string name, string collation) => throw UseMigrations();

        public Task DeleteTable(string name) => throw UseMigrations();

        public Task CreateIndex<T>(IRepository<T> repository, OrderBuilder<T> orderBuilder, string indexName, bool unique = false) where T : BaseEntity => throw UseMigrations();

        public Task DeleteIndex<T>(IRepository<T> repository, string indexName) where T : BaseEntity => throw UseMigrations();

        private static NotSupportedException UseMigrations()
        {
            return new NotSupportedException("The schema is managed by EF Core migrations; change ForeverNoteDbContext and add a migration.");
        }
    }
}
