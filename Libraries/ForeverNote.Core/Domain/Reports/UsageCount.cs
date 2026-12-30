using System;

namespace ForeverNote.Core.Domain.Reports
{
    /// <summary>
    /// How much one account had on one day, without what was in the trash. Only numbers, so it isn't <see cref="IUserOwned"/>:
    /// who may see the reports can read it. What is deleted later leaves no other trace, so this can't be made afterwards.
    /// </summary>
    public class UsageCount : BaseEntity
    {
        /// <summary>In UTC</summary>
        public DateOnly Day { get; set; }

        /// <summary>Whose it is</summary>
        public string UserId { get; set; }

        /// <summary>Without the Inbox, which the app makes itself</summary>
        public int Notebooks { get; set; }

        public int Notes { get; set; }

        public int Projects { get; set; }

        /// <summary>Also the ones that are done</summary>
        public int Tasks { get; set; }
    }
}
