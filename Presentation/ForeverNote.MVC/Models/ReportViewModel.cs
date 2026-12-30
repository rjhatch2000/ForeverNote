using ForeverNote.Services.Reports;

namespace ForeverNote.MVC.Models
{
    public class ReportViewModel
    {
        /// <summary>The periods that can be chosen. 0 is everything.</summary>
        public static IReadOnlyList<(int Days, string Name)> Periods { get; } = [(30, "30 days"), (90, "90 days"), (365, "1 year"), (0, "All")];

        public required int Period { get; init; }
        public required IList<UsageDay> Days { get; init; }
        public required DateTime? CountedOnUtc { get; init; }

        /// <summary>The account that it is about, or null for all of them together</summary>
        public string? AccountId { get; init; }
        public string? AccountEmail { get; init; }

        /// <summary>Whether days are left out because there were too few accounts</summary>
        public bool HidesSmallTotals { get; init; }

        /// <summary>Null when this user can't see the counts of each account</summary>
        public IList<AccountUsage>? Accounts { get; init; }
        public UsageOrder Order { get; init; }
        public int Page { get; init; } = 1;
        public bool HasMore { get; init; }

        public IEnumerable<(string Name, string Key, Func<UsageDay, int> Get)> Measures =>
            new (string Name, string Key, Func<UsageDay, int> Get)[]
            {
                ("Accounts", "accounts", x => x.Accounts),
                ("Notebooks", "notebooks", x => x.Notebooks),
                ("Notes", "notes", x => x.Notes),
                ("Projects", "projects", x => x.Projects),
                ("Tasks", "tasks", x => x.Tasks),
            }.Skip(AccountId == null ? 0 : 1);

        /// <summary>Like +1,234</summary>
        public static string GetChange(int change) => change.ToString("+#,0;-#,0;0", System.Globalization.CultureInfo.InvariantCulture);
    }
}
