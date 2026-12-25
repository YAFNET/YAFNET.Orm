// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace YAF.Orm.Schemas;

/// <summary>
/// The columns of the result of <see cref="SchemaDialect.GetColumnsQuery"/>.
/// </summary>
public sealed class ColumnRow
{
    /// <summary>
    /// Gets or sets the name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the name of the type.
    /// </summary>
    public string DataType { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the type with its length.
    /// </summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the largest number of characters.
    /// </summary>
    public int? MaxLength { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the column can be NULL.
    /// </summary>
    public bool IsNullable { get; set; }

    /// <summary>
    /// Gets or sets the default as the database reports it.
    /// </summary>
    public string? DefaultValue { get; set; }

    /// <summary>
    /// Gets or sets the name of the constraint for the default.
    /// </summary>
    public string? DefaultName { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the database generates the value.
    /// </summary>
    public bool IsAutoIncrement { get; set; }

    /// <summary>
    /// Gets or sets the collation.
    /// </summary>
    public string? CollationName { get; set; }

    /// <summary>
    /// Gets or sets other parts of the column as SQL.
    /// </summary>
    public string? Options { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the database calculates the value.
    /// </summary>
    public bool IsComputed { get; set; }
}
