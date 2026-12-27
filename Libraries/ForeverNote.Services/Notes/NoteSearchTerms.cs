using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ForeverNote.Services.Notes
{
    public static class NoteSearchTerms
    {
        /// <summary>
        /// Splits what the user typed into words. "Words in quotes" stay together.
        /// </summary>
        public static IList<string> Parse(string search)
        {
            // Postgres text can't contain \0
            return Regex.Matches((search ?? "").Replace('\0', ' '), "\"([^\"]+)\"|[^\\s\"]+")
                .Select(x => (x.Groups[1].Success ? x.Groups[1].Value : x.Value).Trim())
                .Where(x => x != "")
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }
}
