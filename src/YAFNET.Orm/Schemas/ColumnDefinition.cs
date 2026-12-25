// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace YAF.Orm.Schemas;

/// <summary>
/// A column as the model wants it.
/// </summary>
/// <param name="Name">The name, not quoted.</param>
/// <param name="Type">The type with its length, in the form in which the database reports it, in upper case.</param>
/// <param name="IsNullable">True if the column can be NULL.</param>
/// <param name="Default">The SQL of the DEFAULT, or null for none.</param>
/// <param name="IsAutoIncrement">True if the database generates the value.</param>
public sealed record ColumnDefinition(string Name, string Type, bool IsNullable, string? Default, bool IsAutoIncrement)
{
    /// <summary>
    /// Gets the collation, or null for the one of the database.
    /// </summary>
    public string? Collation { get; init; }

    /// <summary>
    /// Gets a value indicating whether the model has an empty text as default. A new table has no DEFAULT for it, but a column that is added
    /// to a table with rows needs one.
    /// </summary>
    public bool HasEmptyDefault { get; init; }

    /// <summary>
    /// Gets a value indicating whether the database calculates the value. The model does not know the expression.
    /// </summary>
    public bool IsComputed { get; init; }
}
