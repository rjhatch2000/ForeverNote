using System.Text.RegularExpressions;

namespace ForeverNote.Core.Extensions
{
    public static class StringExtensions
    {
        public static string RegexReplace(this string source, string pattern, string replacement)
        {
            return Regex.Replace(source, pattern, replacement);
        }
    }
}
