using System.Threading.Tasks;

namespace ForeverNote.Services.Tasks
{
    /// <summary>
    /// Copies the backups to the second folder. It isn't a part of the backup task: when the drive isn't connected, that
    /// would make a new backup at every try, and those would push out the older ones.
    /// </summary>
    public class CopyBackupsScheduleTask : IScheduleTask
    {
        private readonly BackupFolders _backupFolders;

        public CopyBackupsScheduleTask(BackupFolders backupFolders)
        {
            _backupFolders = backupFolders;
        }

        public Task Execute() => _backupFolders.CopyToSecondFolder();
    }
}
