using ForeverNote.Core.Domain.Tasks;

namespace ForeverNote.MVC.Models
{
    public class ScheduleTaskViewModel
    {
        // The largest first
        public static readonly IReadOnlyList<(string Name, int Minutes)> Units = [("days", 24 * 60), ("hours", 60), ("minutes", 1)];

        public ScheduleTask Task { get; set; } = null!;
        public bool IsRunning { get; set; }
        public DateTime NextRunUtc { get; set; }

        /// <summary>The largest unit that gives a whole number</summary>
        public int UnitMinutes => Units.First(x => Task.TimeInterval % x.Minutes == 0).Minutes;
    }
}
