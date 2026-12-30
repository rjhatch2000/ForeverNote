using System;

namespace ForeverNote.Core.Domain
{
    /// <summary>
    /// Something that goes to the trash first, and is deleted forever when it was there for <see cref="Trash.DAYS"/> days
    /// </summary>
    public interface ITrashable
    {
        bool IsDeleted { get; set; }

        /// <summary>
        /// When it went to the trash, or null when it isn't there. ForeverNoteDbContext takes care of it.
        /// </summary>
        DateTime? DeletedOnUtc { get; set; }
    }

    public static class Trash
    {
        public const int DAYS = 45;

        /// <summary>What went to the trash before this is deleted forever</summary>
        public static DateTime GetOldestUtc() => DateTime.UtcNow.AddDays(-DAYS);

        /// <returns>The days that are left, where a part of a day counts as one. 0 when it can be deleted at any moment.</returns>
        public static int GetDaysLeft(this ITrashable item, DateTime nowUtc)
        {
            return item.DeletedOnUtc is not { } deletedOn ? DAYS : Math.Clamp((int)Math.Ceiling((deletedOn.AddDays(DAYS) - nowUtc).TotalDays), 0, DAYS);
        }

        /// <summary>For the pages, like "Deleted forever in 12 days"</summary>
        public static string GetDaysLeftText(this ITrashable item)
        {
            return item.GetDaysLeft(DateTime.UtcNow) switch
            {
                0 => "Deleted forever today",
                1 => "Deleted forever in 1 day",
                var days => $"Deleted forever in {days} days",
            };
        }
    }
}
