// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Globalization;

#if MICROSOFT_DATA_SQLITE
using System.Text;

using DateText = System.ReadOnlySpan<char>;
#else
using DateText = System.String;
#endif

namespace YAF.Orm.Sqlite;

/// <summary>
/// The text of a date: yyyy-MM-dd HH:mm:ss, the fraction without zeros at the end, and a Z for UTC. It is the format of existing files.
/// </summary>
internal static class SqliteDate
{
    private const int LengthWithoutFraction = 19;

#if MICROSOFT_DATA_SQLITE
    private const int MaxLength = 28;

#endif
    private static readonly string[] OtherFormats =
    [
        "yyyy-MM-dd",
        "yyyy-MM-dd HH:mm",
        "yyyy-MM-ddTHH:mm",
        "yyyy-MM-dd HH:mm:ss.FFFFFFFK",
        "yyyy-MM-ddTHH:mm:ss.FFFFFFFK"
    ];

    /// <summary>
    /// Writes a date. Only one in UTC has the Z.
    /// </summary>
    public static string Format(DateTime value, DateStyle style = DateStyle.Utc)
    {
        return value.ToString(style == DateStyle.Utc ? "yyyy-MM-dd HH:mm:ss.FFFFFFF'Z'" : "yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Reads a date. A text without a time zone, like the one of CURRENT_TIMESTAMP, is UTC.
    /// </summary>
    public static DateTime Parse(string text)
    {
        if (TryParseStored(text, out var date))
        {
            return date;
        }

        return DateTime.TryParseExact(
            text,
            OtherFormats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out date)
            ? date
            : throw new FormatException($"'{text}' is no date.");
    }

#if MICROSOFT_DATA_SQLITE
    /// <summary>
    /// Reads the bytes of a date without a text.
    /// </summary>
    public static bool TryParseStored(ReadOnlySpan<byte> bytes, out DateTime date)
    {
        date = default;

        if (bytes.Length > MaxLength)
        {
            return false;
        }

        Span<char> text = stackalloc char[MaxLength];
        Encoding.Latin1.GetChars(bytes, text);

        return TryParseStored(text[..bytes.Length], out date);
    }

#endif
    /// <summary>
    /// The fast way for the format this library writes.
    /// </summary>
    private static bool TryParseStored(DateText text, out DateTime date)
    {
        date = default;

        if (text.Length < LengthWithoutFraction
            || text[4] != '-' || text[7] != '-' || text[10] != ' ' || text[13] != ':' || text[16] != ':'
            || !TryReadNumber(text, 0, 4, out var year)
            || !TryReadNumber(text, 5, 2, out var month)
            || !TryReadNumber(text, 8, 2, out var day)
            || !TryReadNumber(text, 11, 2, out var hour)
            || !TryReadNumber(text, 14, 2, out var minute)
            || !TryReadNumber(text, 17, 2, out var second)
            || !TryReadFraction(text, out var ticks))
        {
            return false;
        }

        if (year < 1 || month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month) || hour > 23 || minute > 59 || second > 59)
        {
            return false;
        }

        date = new DateTime(year, month, day, hour, minute, second, DateTimeKind.Utc).AddTicks(ticks);

        return true;
    }

    private static bool TryReadFraction(DateText text, out int ticks)
    {
        ticks = 0;
        var end = text[text.Length - 1] == 'Z' ? text.Length - 1 : text.Length;

        if (end == LengthWithoutFraction)
        {
            return true;
        }

        var digits = end - LengthWithoutFraction - 1;

        if (text[LengthWithoutFraction] != '.' || digits is < 1 or > 7 || !TryReadNumber(text, LengthWithoutFraction + 1, digits, out ticks))
        {
            return false;
        }

        for (; digits < 7; digits++)
        {
            ticks *= 10;
        }

        return true;
    }

    private static bool TryReadNumber(DateText text, int start, int length, out int number)
    {
        number = 0;

        for (var i = start; i < start + length; i++)
        {
            if (text[i] is < '0' or > '9')
            {
                return false;
            }

            number = (number * 10) + text[i] - '0';
        }

        return true;
    }
}
