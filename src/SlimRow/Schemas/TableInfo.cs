// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;
using System.Linq;

namespace SlimRow.Schemas;

/// <summary>
/// A table in the database.
/// </summary>
/// <param name="Columns">The columns.</param>
/// <param name="Constraints">The constraints.</param>
/// <param name="ForeignKeys">The foreign keys.</param>
/// <param name="Indexes">The indexes.</param>
public sealed record TableInfo(
    IReadOnlyList<ColumnInfo> Columns,
    IReadOnlyList<ConstraintInfo> Constraints,
    IReadOnlyList<ForeignKeyInfo> ForeignKeys,
    IReadOnlyList<IndexInfo> Indexes)
{
    /// <summary>
    /// Gets the primary key, or null.
    /// </summary>
    public ConstraintInfo? PrimaryKey => this.Constraints.FirstOrDefault(constraint => constraint.Kind == ConstraintKind.PrimaryKey);
}
