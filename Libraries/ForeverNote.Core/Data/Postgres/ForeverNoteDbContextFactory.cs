using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ForeverNote.Core.Data.Postgres
{
    /// <summary>
    /// Lets "dotnet ef migrations add" run without starting an application. It never connects.
    /// </summary>
    public class ForeverNoteDbContextFactory : IDesignTimeDbContextFactory<ForeverNoteDbContext>
    {
        public ForeverNoteDbContext CreateDbContext(string[] args)
        {
            return new ForeverNoteDbContext(
                new DbContextOptionsBuilder<ForeverNoteDbContext>().UseNpgsql("Host=design-time-only").Options);
        }
    }
}
