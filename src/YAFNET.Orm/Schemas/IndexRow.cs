// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace YAF.Orm.Schemas;

/// <summary>
/// The columns of the result of <see cref="SchemaDialect.GetIndexesQuery"/>: a row for each column of an index.
/// </summary>
public sealed class IndexRow
{
    /// <summary>
    /// Gets or sets the name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the name of the column, or null for an expression and for a column that is only included.
    /// </summary>
    public string? ColumnName { get; set; }

    /// <summary>
    /// Gets or sets the name of a column that is only included.
    /// </summary>
    public string? IncludedColumn { get; set; }

    /// <summary>
    /// Gets or sets the condition of the index. <see cref="SchemaDialect.ReadIndexCondition"/> can change it.
    /// </summary>
    public string? Condition { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the index is unique.
    /// </summary>
    public bool IsUnique { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether it is the index of the primary key.
    /// </summary>
    public bool IsPrimaryKey { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the index belongs to another constraint.
    /// </summary>
    public bool IsConstraint { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether this column and the whole index have nothing special.
    /// </summary>
    public bool IsPlain { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the index has another collation for this column than the table.
    /// </summary>
    public bool HasOwnCollation { get; set; }
}
