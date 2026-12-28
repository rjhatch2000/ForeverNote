using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace ForeverNote.Services.Projects
{
    /// <summary>
    /// The rows of the tables in the file that scripts/Export-TasksInAHat.sql makes. Every line is one row.
    /// </summary>
    public class TasksInAHatExport
    {
        private readonly Dictionary<string, List<Row>> _tables = [];

        public IReadOnlyList<Row> this[string table] => _tables.TryGetValue(table, out var rows) ? rows : [];

        /// <exception cref="TaskImportException"></exception>
        public static async Task<TasksInAHatExport> Read(Stream file)
        {
            var export = new TasksInAHatExport();
            var count = 0;
            int? expectedCount = null;
            // Not reading something wrong is better than losing the letters with accents. UTF-16 is recognized by its first bytes.
            using var reader = new StreamReader(file, new UTF8Encoding(false, true));
            for (var number = 1; ; number++)
            {
                string line;
                try
                {
                    line = await reader.ReadLineAsync();
                }
                catch (DecoderFallbackException)
                {
                    throw new TaskImportException("The letters of this file can't be read. Save the results again with the encoding UTF-8.");
                }
                if (line == null)
                    break;

                line = line.Trim();
                // Some settings put quotes around every line
                if (line.StartsWith('"') && line.EndsWith('"') && line.Length > 1)
                    line = line[1..^1].Replace("\"\"", "\"");
                // The name of the column, or an empty line at the end
                if (line is "" or "Line")
                    continue;

                var (table, row) = Parse(line, number);
                if (table == "End")
                {
                    expectedCount = row.GetInt("Count");
                    continue;
                }
                count++;
                if (!export._tables.TryGetValue(table, out var rows))
                    export._tables[table] = rows = [];
                rows.Add(row);
            }

            if (expectedCount == null)
                throw new TaskImportException(count == 0 ? "There is nothing in this file." : "The end of this file is missing. Run the export again, and save all of its results.");
            if (count != expectedCount)
                throw new TaskImportException($"This file has {count} rows, but the export had {expectedCount}. Run the export again, and save all of its results.");
            return export;
        }

        private static (string Table, Row Row) Parse(string line, int number)
        {
            try
            {
                using var document = JsonDocument.Parse(line);
                var values = document.RootElement.GetProperty("row").EnumerateObject()
                    .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(x => x.Key, x => x.Last().Value.Clone(), StringComparer.OrdinalIgnoreCase);
                return (document.RootElement.GetProperty("table").GetString(), new Row(values));
            }
            catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException)
            {
                throw new TaskImportException(number == 1
                    ? "This is not an export of Tasks in a Hat. Make one with scripts/Export-TasksInAHat.sql."
                    : $"Line {number} of this file is not complete. A very long description can be cut off: in SQL Server Management Studio, " +
                      "raise the number of characters under Tools, Options, Query Results, SQL Server, Results to Grid, and run the export again.");
            }
        }

        /// <summary>
        /// A value that isn't there, because that version of the app didn't have it yet, is the same as an empty one
        /// </summary>
        public class Row(Dictionary<string, JsonElement> values)
        {
            private JsonElement? Get(string name) => values.TryGetValue(name, out var value) && value.ValueKind != JsonValueKind.Null ? value : null;

            public string GetText(string name) => Get(name)?.ToString().Replace("\0", "").Trim() ?? "";

            /// <returns>In the same notation for every table, or null</returns>
            public string GetId(string name) => Guid.TryParse(GetText(name), out var id) ? id.ToString() : null;

            public int? GetInt(string name) => int.TryParse(GetText(name), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) ? number : null;

            public bool Is(string name) => Get(name)?.ValueKind == JsonValueKind.True;

            /// <returns>As UTC, which most of them are</returns>
            public DateTime? GetTime(string name)
            {
                return DateTime.TryParse(GetText(name), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var time) ? time : null;
            }
        }
    }
}
