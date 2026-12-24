// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;

namespace YAF.Orm.Schemas;

/// <summary>
/// A table as the model wants it, with the names of the database.
/// </summary>
/// <param name="Name">The name of the table.</param>
/// <param name="ModelName">The name of the class.</param>
/// <param name="Columns">The columns.</param>
/// <param name="PrimaryKey">The primary key.</param>
/// <param name="UniqueConstraints">The unique constraints.</param>
/// <param name="ForeignKeys">The foreign keys.</param>
/// <param name="Indexes">The indexes.</param>
public sealed record TableDefinition(
    ObjectName Name,
    string ModelName,
    IReadOnlyList<ColumnDefinition> Columns,
    KeyDefinition PrimaryKey,
    IReadOnlyList<KeyDefinition> UniqueConstraints,
    IReadOnlyList<ForeignKeyDefinition> ForeignKeys,
    IReadOnlyList<IndexDefinition> Indexes)
{
    /// <summary>
    /// Checks if a column is the whole primary key.
    /// </summary>
    /// <param name="column">The column.</param>
    /// <returns>True if the key has no other column.</returns>
    public bool IsSingleKey(ColumnDefinition column)
    {
        return this.PrimaryKey.Columns.Count == 1 && this.PrimaryKey.Columns[0] == Guard.NotNull(column, nameof(column)).Name;
    }
}
