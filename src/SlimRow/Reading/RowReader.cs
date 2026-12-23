// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;

namespace SlimRow.Reading;

/// <summary>
/// Reads a row.
/// </summary>
/// <typeparam name="T">The type of the result.</typeparam>
/// <param name="reader">The reader, it stands on the row.</param>
/// <param name="ordinal">The column that is read at the moment, for the message of an exception.</param>
/// <returns>The result.</returns>
internal delegate T ReadRow<out T>(DbDataReader reader, ref int ordinal);

/// <summary>
/// Reads rows with a compiled delegate. It has no state and can be used by several threads.
/// </summary>
/// <typeparam name="T">The type of the result.</typeparam>
/// <param name="read">The delegate.</param>
/// <param name="unusedColumns">The names of the columns that no property takes.</param>
internal sealed class RowReader<T>(ReadRow<T> read, string[] unusedColumns)
{
    /// <summary>
    /// The reader for a statement without a result. The drivers have no row then; if there is one, it has no value.
    /// </summary>
    public static readonly RowReader<T> WithoutColumns = new((DbDataReader _, ref int _) => default!, []);

    /// <summary>
    /// Gets the names of the columns that no property takes. They are always known, so a reader that was compiled without a callback is
    /// also right with one.
    /// </summary>
    public string[] UnusedColumns { get; } = unusedColumns;

    /// <summary>
    /// Reads the current row. If a value can't be converted, the exception names the column.
    /// </summary>
    public T Read(DbDataReader reader)
    {
        var ordinal = 0;

        try
        {
            return read(reader, ref ordinal);
        }
        catch (OverflowException exception)
        {
            throw new OverflowException(GetMessage(reader, ordinal, exception), exception);
        }
        catch (InvalidCastException exception)
        {
            throw new InvalidCastException(GetMessage(reader, ordinal, exception), exception);
        }
        catch (FormatException exception)
        {
            throw new FormatException(GetMessage(reader, ordinal, exception), exception);
        }
    }

    private static string GetMessage(DbDataReader reader, int ordinal, Exception exception)
    {
        return $"The value of the column '{reader.GetName(ordinal)}' can't be read as a part of {typeof(T)}. {exception.Message}";
    }
}
