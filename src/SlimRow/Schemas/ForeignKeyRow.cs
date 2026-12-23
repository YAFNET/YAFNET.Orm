// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace SlimRow.Schemas;

/// <summary>
/// The columns of the result of <see cref="SchemaDialect.GetForeignKeysQuery"/>: a row for each column of a foreign key.
/// </summary>
public sealed class ForeignKeyRow
{
    /// <summary>
    /// Gets or sets the text that is the same in all rows of a foreign key.
    /// </summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the name.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// Gets or sets the name of the column.
    /// </summary>
    public string ColumnName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the schema of the referenced table.
    /// </summary>
    public string? ReferencedSchema { get; set; }

    /// <summary>
    /// Gets or sets the referenced table.
    /// </summary>
    public string ReferencedTable { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the referenced column.
    /// </summary>
    public string? ReferencedColumn { get; set; }

    /// <summary>
    /// Gets or sets the rule for deleted rows.
    /// </summary>
    public string? OnDelete { get; set; }

    /// <summary>
    /// Gets or sets the rule for changed keys.
    /// </summary>
    public string? OnUpdate { get; set; }
}
