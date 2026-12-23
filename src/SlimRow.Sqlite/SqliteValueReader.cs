// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;
using System.Globalization;

namespace SlimRow.Sqlite;

/// <summary>
/// Reads values by the type they are stored with. The drivers cut off numbers that are too large or read a text as 0 without an error, and
/// they do not agree about the type of a column, so their conversions are not used.
/// </summary>
internal static class SqliteValueReader
{
    public static bool IsText(DbDataReader reader, int ordinal)
    {
        return GetStorage(reader, ordinal) == StorageClass.Text;
    }

    public static long ReadInteger(DbDataReader reader, int ordinal)
    {
        return GetStorage(reader, ordinal) switch
        {
            StorageClass.Integer => reader.GetInt64(ordinal),
            StorageClass.Real => checked((long)reader.GetDouble(ordinal)),
            var other => throw Unexpected(other, "a number")
        };
    }

    public static double ReadReal(DbDataReader reader, int ordinal)
    {
        return GetStorage(reader, ordinal) switch
        {
            StorageClass.Integer => reader.GetInt64(ordinal),
            StorageClass.Real => reader.GetDouble(ordinal),
            var other => throw Unexpected(other, "a number")
        };
    }

    public static decimal ReadDecimal(DbDataReader reader, int ordinal)
    {
        return GetStorage(reader, ordinal) switch
        {
            StorageClass.Integer => reader.GetInt64(ordinal),
            StorageClass.Real => (decimal)reader.GetDouble(ordinal),
            var other => throw Unexpected(other, "a number")
        };
    }

    public static bool ReadBoolean(DbDataReader reader, int ordinal)
    {
        return GetStorage(reader, ordinal) switch
        {
            StorageClass.Integer => reader.GetInt64(ordinal) != 0,
            StorageClass.Real => reader.GetDouble(ordinal) != 0,
            var other => throw Unexpected(other, "a bool")
        };
    }

    public static string ReadText(DbDataReader reader, int ordinal)
    {
        return GetStorage(reader, ordinal) switch
        {
            StorageClass.Text => reader.GetString(ordinal),
            StorageClass.Integer => reader.GetInt64(ordinal).ToString(CultureInfo.InvariantCulture),
            StorageClass.Real => reader.GetDouble(ordinal).ToString("R", CultureInfo.InvariantCulture),
            var other => throw Unexpected(other, "a text")
        };
    }

    public static DateTime ReadDate(DbDataReader reader, int ordinal)
    {
        var storage = GetStorage(reader, ordinal);

        return storage == StorageClass.Text
            ? SqliteDate.Parse(reader.GetString(ordinal))
            : throw Unexpected(storage, "a date");
    }

    /// <summary>
    /// Reads a GUID, it is a blob with 16 bytes. The text of a GUID is read as well.
    /// </summary>
    public static Guid ReadGuid(DbDataReader reader, int ordinal)
    {
        var storage = GetStorage(reader, ordinal);

        if (storage == StorageClass.Text)
        {
            return Guid.Parse(reader.GetString(ordinal));
        }

        var bytes = storage == StorageClass.Blob ? GetBytes(reader, ordinal) : throw Unexpected(storage, "a GUID");

        return bytes.Length == 16
            ? new Guid(bytes)
            : throw new InvalidCastException($"A blob with {bytes.Length} bytes is no GUID.");
    }

    public static byte[] ReadBytes(DbDataReader reader, int ordinal)
    {
        var storage = GetStorage(reader, ordinal);

        return storage == StorageClass.Blob ? GetBytes(reader, ordinal) : throw Unexpected(storage, "bytes");
    }

    /// <summary>
    /// Reads a value as it is stored: a long, double, string or byte[].
    /// </summary>
    public static object ReadObject(DbDataReader reader, int ordinal)
    {
        return GetStorage(reader, ordinal) switch
        {
            StorageClass.Integer => reader.GetInt64(ordinal),
            StorageClass.Real => reader.GetDouble(ordinal),
            StorageClass.Text => reader.GetString(ordinal),
            StorageClass.Blob => GetBytes(reader, ordinal),
            var other => throw Unexpected(other, "a value")
        };
    }

    private static InvalidCastException Unexpected(StorageClass storage, string wanted)
    {
        return new InvalidCastException($"The value is stored as {storage}, it is not {wanted}.");
    }

#if MICROSOFT_DATA_SQLITE

    private static StorageClass GetStorage(DbDataReader reader, int ordinal)
    {
        return (StorageClass)SQLitePCL.raw.sqlite3_column_type(((DriverReader)reader).Handle, ordinal);
    }

    private static byte[] GetBytes(DbDataReader reader, int ordinal)
    {
        return reader.GetFieldValue<byte[]>(ordinal);
    }

#else

    private static StorageClass GetStorage(DbDataReader reader, int ordinal)
    {
        return (StorageClass)((DriverReader)reader).GetFieldAffinity(ordinal);
    }

    private static byte[] GetBytes(DbDataReader reader, int ordinal)
    {
        var bytes = new byte[reader.GetBytes(ordinal, 0, null, 0, 0)];
        reader.GetBytes(ordinal, 0, bytes, 0, bytes.Length);

        return bytes;
    }

#endif
}
