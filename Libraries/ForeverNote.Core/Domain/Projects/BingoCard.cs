using System;
using System.Collections.Generic;

namespace ForeverNote.Core.Domain.Projects
{
    /// <summary>
    /// A card with tasks. Whoever has done all of a row, a column or a diagonal gets a reward. There is one at a time.
    /// </summary>
    public class BingoCard : BaseEntity, IUserOwned
    {
        public string UserId { get; set; }

        /// <summary>How many rows, and how many columns</summary>
        public int Size { get; set; }

        private IList<string> _taskIds;

        /// <summary>Row by row. An empty id is a free square. Those tasks can be gone.</summary>
        public IList<string> TaskIds
        {
            get => _taskIds ??= [];
            set => _taskIds = value;
        }

        /// <summary>Where the tasks came from. That hat can be gone.</summary>
        public string HatId { get; set; }

        /// <summary>The one that was drawn, or null. It can be done since.</summary>
        public string TaskId { get; set; }

        /// <summary>The task that is the reward, or null for a surprise. It can be done or gone since.</summary>
        public string RewardId { get; set; }

        public DateTime? RewardTakenOnUtc { get; set; }
    }
}
