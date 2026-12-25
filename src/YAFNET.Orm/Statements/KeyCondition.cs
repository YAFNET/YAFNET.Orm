// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections;
using System.Linq;

using YAF.Orm.Models;
using YAF.Orm.Text;

namespace YAF.Orm;

/// <summary>
/// Conditions that find rows by their key.
/// </summary>
internal static class KeyCondition
{
    /// <summary>
    /// Gets the key of a class whose key has one column.
    /// </summary>
    public static ColumnModel GetSingleKey(EntityModel model)
    {
        return model.PrimaryKey.Count == 1
            ? model.PrimaryKey[0]
            : throw new InvalidOperationException($"{model.Name} has a primary key with {model.PrimaryKey.Count} columns, one is needed.");
    }

    /// <summary>
    /// Compares a column with a stored value. The same text is an assignment in an UPDATE.
    /// </summary>
    public static SqlFragment Match(Dialect dialect, ColumnModel column, object? value)
    {
        return SqlFragment.Of(dialect.QuoteColumn(column), " = ", ToParameter(dialect, column, value));
    }

    /// <summary>
    /// Finds the rows with one of the values. Without a value no row is found.
    /// </summary>
    public static SqlFragment MatchAny(Dialect dialect, ColumnModel column, IEnumerable values)
    {
        SqlFragment[] items =
        [
            .. values.Cast<object?>().Select(value => ToColumn(
                dialect,
                column,
                new ParameterFragment(
                    column.ToStoredValue(value) ?? throw new ArgumentException($"One of the values for {column} is null."),
                    value!.GetType(),
                    isListItem: true)))
        ];

        return items.Length == 0
            ? "1 = 0"
            : SqlFragment.Of(dialect.QuoteColumn(column), " IN (", new ListFragment(items), ")");
    }

    /// <summary>
    /// Finds the row of an entity by all columns of the key.
    /// </summary>
    public static SqlFragment MatchEntity(Dialect dialect, EntityModel model, object entity)
    {
        return model.PrimaryKey.Count == 0
            ? throw new InvalidOperationException($"{model.Name} has no primary key.")
            : new CompositeFragment([.. model.PrimaryKey.Select(column => Match(dialect, column, column.GetValue(entity)))], " AND ");
    }

    public static SqlFragment ToParameter(Dialect dialect, ColumnModel column, object? value)
    {
        return ToColumn(dialect, column, new ParameterFragment(value, column.IsEnumText ? typeof(string) : column.ValueType));
    }

    private static SqlFragment ToColumn(Dialect dialect, ColumnModel column, ParameterFragment value)
    {
        return column.ValueType == typeof(DateTime) || column.ValueType == typeof(DateTimeOffset) ? dialect.ConvertDate(value, null, column) : value;
    }
}
