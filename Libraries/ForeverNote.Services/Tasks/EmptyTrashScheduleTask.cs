using ForeverNote.Core.Domain;
using ForeverNote.Services.Notes;
using ForeverNote.Services.Projects;
using System.Threading.Tasks;

namespace ForeverNote.Services.Tasks
{
    /// <summary>
    /// Deletes what was in the trash for <see cref="Trash.DAYS"/> days, of all users
    /// </summary>
    public class EmptyTrashScheduleTask : IScheduleTask
    {
        private readonly ITrashService _trashService;
        private readonly ProjectService _projectService;

        public EmptyTrashScheduleTask(ITrashService trashService, ProjectService projectService)
        {
            _trashService = trashService;
            _projectService = projectService;
        }

        public async Task Execute()
        {
            var oldest = Trash.GetOldestUtc();
            await _trashService.DeleteNotesFromBefore(oldest);
            await _projectService.DeleteTrashFromBefore(oldest);
        }
    }
}
