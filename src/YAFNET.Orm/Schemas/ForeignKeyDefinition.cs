// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;

namespace YAF.Orm.Schemas;

/// <summary>
/// A foreign key as the model wants it.
/// </summary>
/// <param name="Name">The name.</param>
/// <param name="Columns">The names of the columns.</param>
/// <param name="ReferencedTable">The referenced table.</param>
/// <param name="ReferencedColumns">The names of the referenced columns.</param>
/// <param name="OnDelete">The rule for deleted rows, for example CASCADE, or null if they can't be deleted.</param>
public sealed record ForeignKeyDefinition(
    string Name,
    IReadOnlyList<string> Columns,
    ObjectName ReferencedTable,
    IReadOnlyList<string> ReferencedColumns,
    string? OnDelete);
