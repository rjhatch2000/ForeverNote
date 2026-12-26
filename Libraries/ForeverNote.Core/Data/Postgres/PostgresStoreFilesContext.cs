using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Threading.Tasks;

namespace ForeverNote.Core.Data.Postgres
{
    public class PostgresStoreFilesContext : IStoreFilesContext
    {
        private readonly ForeverNoteDbContext _context;

        public PostgresStoreFilesContext(ForeverNoteDbContext context)
        {
            _context = context;
        }

        public Task<byte[]> BucketDownload(string id)
        {
            return _context.Set<StoredFile>().Where(x => x.Id == id).Select(x => x.Content).SingleAsync();
        }

        public Task BucketDelete(string id)
        {
            return _context.Set<StoredFile>().Where(x => x.Id == id).ExecuteDeleteAsync();
        }

        public async Task<string> BucketUploadFromBytes(string filename, byte[] source)
        {
            var file = new StoredFile { Filename = filename, Content = source };
            _ = _context.Add(file);
            try
            {
                _ = await _context.SaveChangesAsync();
            }
            finally
            {
                _context.ChangeTracker.Clear();
            }
            return file.Id;
        }
    }
}
