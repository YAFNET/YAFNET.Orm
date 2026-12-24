// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;

namespace YAF.Orm.Schemas;

/// <summary>
/// A foreign key in the database.
/// </summary>
/// <param name="Name">The name, or null for SQLite, which does not report it.</param>
/// <param name="Columns">The names of the columns.</param>
/// <param name="ReferencedTable">The referenced table.</param>
/// <param name="ReferencedColumns">The names of the referenced columns.</param>
/// <param name="OnDelete">The rule for deleted rows, for example CASCADE, or null if they can't be deleted.</param>
public sealed record ForeignKeyInfo(
    string? Name,
    IReadOnlyList<string> Columns,
    ObjectName ReferencedTable,
    IReadOnlyList<string> ReferencedColumns,
    string? OnDelete)
{
    /// <summary>
    /// Gets the rule for changed keys, for example CASCADE, or null if they can't be changed. A model always wants the last.
    /// </summary>
    public string? OnUpdate { get; init; }
}
