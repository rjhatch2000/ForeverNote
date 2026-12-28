using System;
using System.Collections.Generic;
using System.Linq;

namespace ForeverNote.Services.Notes
{
    /// <summary>
    /// Tags of notes, projects and tasks as someone types them
    /// </summary>
    public static class TagText
    {
        /// <param name="tags">Separated by commas</param>
        /// <param name="tagsInUse">A tag that is one of these is written the same way</param>
        public static IList<string> Parse(string tags, IEnumerable<string> tagsInUse)
        {
            var names = (tags ?? "").Replace('\0', ' ')
                .Split(',')
                // "#work" is the same as "work"
                .Select(x => string.Join(' ', x.Split((char[])null, StringSplitOptions.RemoveEmptyEntries)).TrimStart('#').Trim())
                .Where(x => x != "")
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (names.Count == 0)
                return names;

            var inUse = tagsInUse.ToList();
            return names.Select(name => inUse.FirstOrDefault(x => x.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? name).ToList();
        }
    }
}
