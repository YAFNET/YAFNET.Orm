// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Globalization;

namespace YAF.Orm.Text;

/// <summary>
/// Reduces the types of values to those every database can store: int, long, decimal, double, bool, string, Guid, byte[] and
/// a DateTime in UTC.
/// </summary>
internal static class ValueNormalizer
{
    /// <summary>
    /// Converts a value; DBNull is null, an enum its number, a TimeSpan its ticks.
    /// </summary>
    public static object? Normalize(object? value)
    {
        return value switch
        {
            null or DBNull => null,
            Enum => Normalize(Convert.ChangeType(value, Enum.GetUnderlyingType(value.GetType()), CultureInfo.InvariantCulture)),
            int or long or string or bool or decimal or double or Guid or byte[] => value,
            byte number => (int)number,
            sbyte number => (int)number,
            short number => (int)number,
            ushort number => (int)number,
            uint number => (long)number,
            ulong number => (decimal)number,
            float number => (double)number,
            char letter => letter.ToString(),
            DateTime date => ToUtc(date),
            DateTimeOffset date => date.UtcDateTime,
            TimeSpan span => span.Ticks,
            _ => throw new NotSupportedException($"A value of the type {value.GetType()} can't be used in SQL.")
        };
    }

    /// <summary>
    /// Gets the type a value has after <see cref="Normalize"/>, or object for a type that is not known.
    /// </summary>
    public static Type NormalizeType(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;

        if (type == typeof(Guid) || type == typeof(byte[]))
        {
            return type;
        }

        if (type == typeof(DateTimeOffset))
        {
            return typeof(DateTime);
        }

        if (type == typeof(TimeSpan))
        {
            return typeof(long);
        }

        // the code of an enum is the one of its number
        return Type.GetTypeCode(type) switch
        {
            TypeCode.SByte or TypeCode.Byte or TypeCode.Int16 or TypeCode.UInt16 or TypeCode.Int32 => typeof(int),
            TypeCode.UInt32 or TypeCode.Int64 => typeof(long),
            TypeCode.UInt64 or TypeCode.Decimal => typeof(decimal),
            TypeCode.Single or TypeCode.Double => typeof(double),
            TypeCode.Char or TypeCode.String => typeof(string),
            TypeCode.Boolean => typeof(bool),
            TypeCode.DateTime => typeof(DateTime),
            _ => typeof(object)
        };
    }

    /// <summary>
    /// Checks the type of a value, it is never a nullable one.
    /// </summary>
    public static bool IsSupported(Type type)
    {
        return type.IsEnum || type == typeof(Guid) || type == typeof(byte[]) || type == typeof(DateTimeOffset) || type == typeof(TimeSpan)
               || Type.GetTypeCode(type) != TypeCode.Object;
    }

    public static bool IsInteger(object? value)
    {
        return value is int or long or short or byte or sbyte or ushort or uint or ulong or Enum;
    }

    public static DateTime ToUtc(DateTime date)
    {
        return date.Kind switch
        {
            DateTimeKind.Utc => date,
            DateTimeKind.Local => date.ToUniversalTime(),
            _ => DateTime.SpecifyKind(date, DateTimeKind.Utc)
        };
    }
}
