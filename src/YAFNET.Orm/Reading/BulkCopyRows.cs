// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Runtime.ExceptionServices;

using YAF.Orm.Models;

namespace YAF.Orm;

/// <summary>
/// The rows of a bulk copy as a driver can read them. The entities are read one after the other, and the values are converted like those of
/// parameters.
/// </summary>
public sealed class BulkCopyRows : DbDataReader
{
    private readonly Dialect dialect;

    private readonly IEnumerable<object?> entities;

    private readonly object?[] values;

    private IEnumerator<object?>? current;

    private ExceptionDispatchInfo? error;

    private bool isClosed;

    internal BulkCopyRows(Dialect dialect, EntityModel model, IEnumerable<object?> entities)
    {
        this.dialect = dialect;
        this.TableName = dialect.QuoteTable(model);
        this.Columns = model.InsertColumns;
        this.ColumnNames = [.. this.Columns.Select(column => dialect.Naming.GetColumnName(column.Name))];
        this.values = new object?[this.Columns.Count];
        this.entities = entities;
    }

    /// <summary>
    /// Gets the quoted name of the table with its schema.
    /// </summary>
    public string TableName { get; }

    /// <summary>
    /// Gets the columns, without the ones the database generates or computes.
    /// </summary>
    public IReadOnlyList<ColumnModel> Columns { get; }

    /// <summary>
    /// Gets the names of the columns in the database, not quoted.
    /// </summary>
    public IReadOnlyList<string> ColumnNames { get; }

    /// <summary>
    /// Gets the quoted names of the columns with commas between them.
    /// </summary>
    public string ColumnList => string.Join(", ", this.ColumnNames.Select(this.dialect.QuoteName));

    /// <summary>
    /// Gets or sets the last conversion of a value that is not null, for a driver that needs another one than for a parameter.
    /// It gets the position of the column and the value.
    /// </summary>
    public Func<int, object, object>? Convert { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the rows end after an error of the application, instead of an exception in the middle of the
    /// driver. <see cref="ThrowError"/> throws it afterwards.
    /// </summary>
    public bool EndsAfterError { get; set; }

    /// <summary>
    /// Gets the number of rows that were read.
    /// </summary>
    public int Count { get; private set; }

    /// <inheritdoc />
    public override int FieldCount => this.values.Length;

    /// <inheritdoc />
    public override int Depth => 0;

    /// <inheritdoc />
    public override bool HasRows => true;

    /// <inheritdoc />
    public override bool IsClosed => this.isClosed;

    /// <inheritdoc />
    public override int RecordsAffected => -1;

    /// <inheritdoc />
    public override object this[int ordinal] => this.GetValue(ordinal);

    /// <inheritdoc />
    public override object this[string name] => this.GetValue(this.GetOrdinal(name));

    /// <summary>
    /// Throws the error that has ended the rows, see <see cref="EndsAfterError"/>.
    /// </summary>
    public void ThrowError()
    {
        this.error?.Throw();
    }

    /// <inheritdoc />
    public override bool Read()
    {
        try
        {
            return this.error == null && this.ReadEntity();
        }
        catch (Exception exception) when (this.EndsAfterError)
        {
            this.error = ExceptionDispatchInfo.Capture(exception);

            return false;
        }
    }

    /// <inheritdoc />
    public override bool NextResult()
    {
        return false;
    }

    private bool ReadEntity()
    {
        this.current ??= this.entities.GetEnumerator();

        if (!this.current.MoveNext())
        {
            return false;
        }

        var entity = Guard.NotNull(this.current.Current, nameof(this.entities));

        for (var i = 0; i < this.values.Length; i++)
        {
            var value = this.dialect.ToParameterValue(this.Columns[i].GetValue(entity));
            this.values[i] = value == null || this.Convert == null ? value : this.Convert(i, value);
        }

        this.Count++;

        return true;
    }

    /// <inheritdoc />
    public override object GetValue(int ordinal)
    {
        return this.values[ordinal] ?? DBNull.Value;
    }

    /// <inheritdoc />
    public override int GetValues(object[] values)
    {
        var count = Math.Min(Guard.NotNull(values, nameof(values)).Length, this.values.Length);

        for (var i = 0; i < count; i++)
        {
            values[i] = this.GetValue(i);
        }

        return count;
    }

    /// <inheritdoc />
    public override bool IsDBNull(int ordinal)
    {
        return this.values[ordinal] == null;
    }

    /// <inheritdoc />
    public override string GetName(int ordinal)
    {
        return this.ColumnNames[ordinal];
    }

    /// <inheritdoc />
    public override int GetOrdinal(string name)
    {
        for (var i = 0; i < this.ColumnNames.Count; i++)
        {
            if (this.ColumnNames[i] == name)
            {
                return i;
            }
        }

        throw new ArgumentException($"There is no column {name}.", nameof(name));
    }

    /// <inheritdoc />
    public override Type GetFieldType(int ordinal)
    {
        return this.values[ordinal]?.GetType() ?? typeof(object);
    }

    /// <inheritdoc />
    public override string GetDataTypeName(int ordinal)
    {
        return this.GetFieldType(ordinal).Name;
    }

    /// <inheritdoc />
    public override bool GetBoolean(int ordinal) => (bool)this.GetValue(ordinal);

    /// <inheritdoc />
    public override byte GetByte(int ordinal) => (byte)this.GetValue(ordinal);

    /// <inheritdoc />
    public override char GetChar(int ordinal) => (char)this.GetValue(ordinal);

    /// <inheritdoc />
    public override DateTime GetDateTime(int ordinal) => (DateTime)this.GetValue(ordinal);

    /// <inheritdoc />
    public override decimal GetDecimal(int ordinal) => (decimal)this.GetValue(ordinal);

    /// <inheritdoc />
    public override double GetDouble(int ordinal) => (double)this.GetValue(ordinal);

    /// <inheritdoc />
    public override float GetFloat(int ordinal) => (float)this.GetValue(ordinal);

    /// <inheritdoc />
    public override Guid GetGuid(int ordinal) => (Guid)this.GetValue(ordinal);

    /// <inheritdoc />
    public override short GetInt16(int ordinal) => (short)this.GetValue(ordinal);

    /// <inheritdoc />
    public override int GetInt32(int ordinal) => (int)this.GetValue(ordinal);

    /// <inheritdoc />
    public override long GetInt64(int ordinal) => (long)this.GetValue(ordinal);

    /// <inheritdoc />
    public override string GetString(int ordinal) => (string)this.GetValue(ordinal);

    /// <inheritdoc />
    public override long GetBytes(int ordinal, long dataOffset, byte[]? buffer, int bufferOffset, int length)
    {
        return Copy((byte[])this.GetValue(ordinal), dataOffset, buffer, bufferOffset, length);
    }

    /// <inheritdoc />
    public override long GetChars(int ordinal, long dataOffset, char[]? buffer, int bufferOffset, int length)
    {
        return Copy(((string)this.GetValue(ordinal)).ToCharArray(), dataOffset, buffer, bufferOffset, length);
    }

    /// <inheritdoc />
    public override IEnumerator GetEnumerator()
    {
        return new DbEnumerator(this);
    }

    /// <inheritdoc />
    public override void Close()
    {
        if (!this.isClosed)
        {
            this.isClosed = true;
            this.current?.Dispose();
        }
    }

    /// <summary>
    /// Copies a part of a value. Without a buffer the result is the length of the whole value.
    /// </summary>
    private static long Copy(Array value, long offset, Array? buffer, int bufferOffset, int length)
    {
        if (buffer == null)
        {
            return value.Length;
        }

        var count = Math.Max(0, Math.Min(length, value.Length - offset));
        Array.Copy(value, offset, buffer, bufferOffset, count);

        return count;
    }
}
