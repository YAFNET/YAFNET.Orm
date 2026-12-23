// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using SlimRow.Text;

namespace SlimRow;

/// <summary>
/// A part of a SQL text. Values, columns and sub-queries stay parts until the text is written, so names and parameters are never
/// replaced in a text. A fragment can't be changed.
/// </summary>
public abstract class SqlFragment
{
    private protected SqlFragment()
    {
    }

    /// <summary>
    /// Uses a text as SQL.
    /// </summary>
    /// <param name="sql">The SQL.</param>
    public static implicit operator SqlFragment(string sql)
    {
        return new TextFragment(sql);
    }

    /// <summary>
    /// Joins fragments without a separator.
    /// </summary>
    /// <param name="parts">The fragments; a string is SQL text.</param>
    /// <returns>The new fragment.</returns>
    public static SqlFragment Of(params SqlFragment[] parts)
    {
        return new CompositeFragment(Guard.NotNull(parts, nameof(parts)), string.Empty);
    }

    /// <summary>
    /// Creates a value that becomes a parameter.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The new fragment.</returns>
    public static SqlFragment Parameter(object? value)
    {
        return new ParameterFragment(value, value?.GetType() ?? typeof(object));
    }

    internal abstract void WriteTo(SqlWriter writer);
}
