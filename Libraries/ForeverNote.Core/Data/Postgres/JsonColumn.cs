using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ForeverNote.Core.Data.Postgres
{
    /// <summary>
    /// Stores a list of objects in a single jsonb column
    /// </summary>
    internal static class JsonColumn
    {
        private static readonly JsonSerializerOptions Options = new()
        {
            PreferredObjectCreationHandling = JsonObjectCreationHandling.Populate
        };

        public static bool IsObjectList(Type type)
        {
            var element = type.IsGenericType && typeof(System.Collections.IEnumerable).IsAssignableFrom(type)
                ? type.GetGenericArguments().Last()
                : null;
            return element is { IsClass: true } && element != typeof(string);
        }

        public static void Configure(PropertyBuilder property)
        {
            var type = property.Metadata.ClrType;
            _ = property
                .HasConversion(
                    (ValueConverter)Activator.CreateInstance(typeof(Converter<>).MakeGenericType(type)),
                    (ValueComparer)Activator.CreateInstance(typeof(Comparer<>).MakeGenericType(type)))
                .HasColumnType("jsonb");
        }

        private static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

        private static T Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json, Options);

        private sealed class Converter<T> : ValueConverter<T, string>
        {
            public Converter() : base(v => Serialize(v), v => Deserialize<T>(v))
            {
            }
        }

        private sealed class Comparer<T> : ValueComparer<T>
        {
            public Comparer() : base(
                (a, b) => Serialize(a) == Serialize(b),
                v => Serialize(v).GetHashCode(),
                v => Deserialize<T>(Serialize(v)))
            {
            }
        }
    }
}
