using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using System;

namespace ForeverNote.Core.Data.Postgres
{
    /// <summary>
    /// "timestamp with time zone" only accepts UTC values. Unspecified values are taken as UTC already.
    /// </summary>
    public class UtcDateTimeConverter : ValueConverter<DateTime, DateTime>
    {
        public UtcDateTimeConverter() : base(v => ToUtc(v), v => DateTime.SpecifyKind(v, DateTimeKind.Utc))
        {
        }

        private static DateTime ToUtc(DateTime value)
        {
            return value.Kind == DateTimeKind.Local
                ? value.ToUniversalTime()
                : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        }
    }
}
