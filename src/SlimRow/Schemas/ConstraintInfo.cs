// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;

namespace SlimRow.Schemas;

/// <summary>
/// A constraint in the database.
/// </summary>
/// <param name="Name">The name, or null for SQLite, which does not report it.</param>
/// <param name="Kind">The kind.</param>
/// <param name="Columns">The names of the columns. A check of the whole table can have none.</param>
public sealed record ConstraintInfo(string? Name, ConstraintKind Kind, IReadOnlyList<string> Columns);
