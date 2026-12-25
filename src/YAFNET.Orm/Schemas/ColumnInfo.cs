// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace YAF.Orm.Schemas;

/// <summary>
/// A column in the database.
/// </summary>
/// <param name="Name">The name.</param>
/// <param name="DataType">The name of the type as the database reports it, without the length; in SQLite the type as it was declared.</param>
/// <param name="Type">The type with its length, in upper case.</param>
/// <param name="IsNullable">True if the column can be NULL.</param>
public sealed record ColumnInfo(string Name, string DataType, string Type, bool IsNullable)
{
    /// <summary>
    /// Gets the largest number of characters, or null if there is no limit or the column is no text.
    /// </summary>
    public int? MaxLength { get; init; }

    /// <summary>
    /// Gets the SQL of the DEFAULT, or null for none.
    /// </summary>
    public string? Default { get; init; }

    /// <summary>
    /// Gets the name of the constraint for the DEFAULT. Only SQL Server has one.
    /// </summary>
    public string? DefaultName { get; init; }

    /// <summary>
    /// Gets a value indicating whether the database generates the value.
    /// </summary>
    public bool IsAutoIncrement { get; init; }

    /// <summary>
    /// Gets the collation if it can be another one than the one of the database, otherwise null.
    /// </summary>
    public string? Collation { get; init; }

    /// <summary>
    /// Gets other parts of the column as SQL that would be lost if a statement did not repeat them. Only MySQL needs it. In PostgreSQL
    /// it is the sequence that gives the values of the column.
    /// </summary>
    public string? Options { get; init; }

    /// <summary>
    /// Gets a value indicating whether the database calculates the value with an expression. Only MySQL and SQLite report it, the others change
    /// such a column without losing its expression.
    /// </summary>
    public bool IsComputed { get; init; }
}
