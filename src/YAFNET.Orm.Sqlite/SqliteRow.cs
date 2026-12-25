// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;
using System.Globalization;

#if MICROSOFT_DATA_SQLITE
using SQLitePCL;
#endif

namespace YAF.Orm.Sqlite;

/// <summary>
/// Reads the values of a row by the type they are stored with. The drivers cut off numbers that are too large or read a text as 0 without
/// an error, and they do not agree about the type of a column, so their conversions are not used. <see cref="IsNull"/> has to be called
/// first for each value: it asks for the type, and the driver is asked only once.
/// </summary>
internal struct SqliteRow(DbDataReader reader)
{
#if MICROSOFT_DATA_SQLITE
    private readonly sqlite3_stmt statement = ((DriverReader)reader).Handle!;
#else
    private readonly DriverReader reader = (DriverReader)reader;
#endif

    private StorageClass storage;

    public readonly bool IsText => this.storage == StorageClass.Text;

    /// <summary>
    /// Goes to a value, and checks if it is NULL.
    /// </summary>
    public bool IsNull(int ordinal)
    {
        this.storage = this.GetStorage(ordinal);

        return this.storage == StorageClass.Null;
    }

    public readonly long ReadInteger(int ordinal)
    {
        return this.storage switch
        {
            StorageClass.Integer => this.GetInteger(ordinal),
            StorageClass.Real => checked((long)this.GetReal(ordinal)),
            var other => throw Unexpected(other, "a number")
        };
    }

    public readonly double ReadReal(int ordinal)
    {
        return this.storage switch
        {
            StorageClass.Integer => this.GetInteger(ordinal),
            StorageClass.Real => this.GetReal(ordinal),
            var other => throw Unexpected(other, "a number")
        };
    }

    /// <summary>
    /// Reads a decimal. .NET rounds the number to 15 digits, but a stored one can have 17. The last digits of a calculated number are not
    /// exact, so it stays rounded.
    /// </summary>
    public readonly decimal ReadDecimal(int ordinal)
    {
        if (this.storage != StorageClass.Real)
        {
            return this.storage == StorageClass.Integer ? this.GetInteger(ordinal) : throw Unexpected(this.storage, "a number");
        }

        var value = this.GetReal(ordinal);
        var rounded = (decimal)value;

#pragma warning disable S1244 // it is only the same number if no digit is lost
        if ((double)rounded == value || !this.IsColumn(ordinal))
        {
            return rounded;
        }

        // .NET Framework does not find the shortest text with the format R
        var text = value.ToString("G16", CultureInfo.InvariantCulture);

        if (double.Parse(text, CultureInfo.InvariantCulture) != value)
        {
            text = value.ToString("G17", CultureInfo.InvariantCulture);
        }
#pragma warning restore S1244

        return decimal.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    public readonly bool ReadBoolean(int ordinal)
    {
        return this.storage switch
        {
            StorageClass.Integer => this.GetInteger(ordinal) != 0,
            StorageClass.Real => this.GetReal(ordinal) != 0,
            var other => throw Unexpected(other, "a bool")
        };
    }

    public readonly string ReadText(int ordinal)
    {
        return this.storage switch
        {
            StorageClass.Text => this.GetText(ordinal),
            StorageClass.Integer => this.GetInteger(ordinal).ToString(CultureInfo.InvariantCulture),
            StorageClass.Real => this.GetReal(ordinal).ToString("R", CultureInfo.InvariantCulture),
            var other => throw Unexpected(other, "a text")
        };
    }

    public readonly DateTime ReadDate(int ordinal)
    {
        return this.storage == StorageClass.Text ? this.GetDate(ordinal) : throw Unexpected(this.storage, "a date");
    }

    /// <summary>
    /// Reads a GUID, it is a blob with 16 bytes. The text of a GUID is read as well.
    /// </summary>
    public readonly Guid ReadGuid(int ordinal)
    {
        return this.storage switch
        {
            StorageClass.Blob => this.GetGuid(ordinal),
            StorageClass.Text => Guid.Parse(this.GetText(ordinal)),
            var other => throw Unexpected(other, "a GUID")
        };
    }

    public readonly byte[] ReadBytes(int ordinal)
    {
        return this.storage == StorageClass.Blob ? this.GetBytes(ordinal) : throw Unexpected(this.storage, "bytes");
    }

    /// <summary>
    /// Reads a value as it is stored: a long, double, string or byte[].
    /// </summary>
    public readonly object ReadObject(int ordinal)
    {
        return this.storage switch
        {
            StorageClass.Integer => this.GetInteger(ordinal),
            StorageClass.Real => this.GetReal(ordinal),
            StorageClass.Text => this.GetText(ordinal),
            StorageClass.Blob => this.GetBytes(ordinal),
            var other => throw Unexpected(other, "a value")
        };
    }

    private static InvalidCastException Unexpected(StorageClass storage, string wanted)
    {
        return new InvalidCastException($"The value is stored as {storage}, it is not {wanted}.");
    }

    private static InvalidCastException NoGuid(long length)
    {
        return new InvalidCastException($"A blob with {length} bytes is no GUID.");
    }

#if MICROSOFT_DATA_SQLITE

    // the methods of the driver ask for the type again, and a blob or date would need an array or a text

    private readonly StorageClass GetStorage(int ordinal)
    {
        return (StorageClass)raw.sqlite3_column_type(this.statement, ordinal);
    }

    private readonly long GetInteger(int ordinal)
    {
        return raw.sqlite3_column_int64(this.statement, ordinal);
    }

    private readonly double GetReal(int ordinal)
    {
        return raw.sqlite3_column_double(this.statement, ordinal);
    }

    /// <summary>
    /// Checks if the value comes from a column of a table. An expression has no declared type.
    /// </summary>
    private readonly bool IsColumn(int ordinal)
    {
        return !string.IsNullOrEmpty(raw.sqlite3_column_decltype(this.statement, ordinal).utf8_to_string());
    }

    private readonly string GetText(int ordinal)
    {
        return raw.sqlite3_column_text(this.statement, ordinal).utf8_to_string();
    }

    private readonly byte[] GetBytes(int ordinal)
    {
        return raw.sqlite3_column_blob(this.statement, ordinal).ToArray();
    }

    private readonly Guid GetGuid(int ordinal)
    {
        var bytes = raw.sqlite3_column_blob(this.statement, ordinal);

        return bytes.Length == 16 ? new Guid(bytes) : throw NoGuid(bytes.Length);
    }

    /// <summary>
    /// Reads a date from the bytes in the file. They can be UTF-16, then it is not the known format and the text is read.
    /// </summary>
    private readonly DateTime GetDate(int ordinal)
    {
        return SqliteDate.TryParseStored(raw.sqlite3_column_blob(this.statement, ordinal), out var date)
            ? date
            : SqliteDate.Parse(this.GetText(ordinal));
    }

#else

    [ThreadStatic]
    private static byte[]? guidBuffer;

    private readonly StorageClass GetStorage(int ordinal)
    {
        return (StorageClass)this.reader.GetFieldAffinity(ordinal);
    }

    private readonly long GetInteger(int ordinal)
    {
        return this.reader.GetInt64(ordinal);
    }

    private readonly double GetReal(int ordinal)
    {
        return this.reader.GetDouble(ordinal);
    }

    /// <summary>
    /// Checks if the value comes from a column of a table. An expression has none.
    /// </summary>
    private readonly bool IsColumn(int ordinal)
    {
        return !string.IsNullOrEmpty(this.reader.GetTableName(ordinal));
    }

    private readonly string GetText(int ordinal)
    {
        return this.reader.GetString(ordinal);
    }

    private readonly byte[] GetBytes(int ordinal)
    {
        var bytes = new byte[this.reader.GetBytes(ordinal, 0, null, 0, 0)];
        this.reader.GetBytes(ordinal, 0, bytes, 0, bytes.Length);

        return bytes;
    }

    private readonly Guid GetGuid(int ordinal)
    {
        // the driver gives the number of bytes it copied, so a blob that is too long needs one byte more
#pragma warning disable S2696 // the field is not shared, every thread has its own buffer
        var bytes = guidBuffer ??= new byte[17];
#pragma warning restore S2696

        if (this.reader.GetBytes(ordinal, 0, bytes, 0, bytes.Length) != 16)
        {
            throw NoGuid(this.reader.GetBytes(ordinal, 0, null, 0, 0));
        }

        return new Guid(
            BitConverter.ToInt32(bytes, 0),
            BitConverter.ToInt16(bytes, 4),
            BitConverter.ToInt16(bytes, 6),
            bytes[8],
            bytes[9],
            bytes[10],
            bytes[11],
            bytes[12],
            bytes[13],
            bytes[14],
            bytes[15]);
    }

    private readonly DateTime GetDate(int ordinal)
    {
        return SqliteDate.Parse(this.reader.GetString(ordinal));
    }

#endif
}
