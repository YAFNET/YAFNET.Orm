// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;

namespace YAF.Orm.Schemas;

/// <summary>
/// An index in the database.
/// </summary>
/// <param name="Name">The name.</param>
/// <param name="Columns">The names of the columns, without those that are only included and without expressions.</param>
/// <param name="IsUnique">True if the index is unique.</param>
public sealed record IndexInfo(string Name, IReadOnlyList<string> Columns, bool IsUnique)
{
    /// <summary>
    /// Gets a value indicating whether it is the index of the primary key.
    /// </summary>
    public bool IsPrimaryKey { get; init; }

    /// <summary>
    /// Gets a value indicating whether the index belongs to a unique constraint, or in MySQL to a foreign key.
    /// </summary>
    public bool IsConstraint { get; init; }

    /// <summary>
    /// Gets a value indicating whether the index only has columns. It is false for an index with a condition, included columns, expressions or
    /// a special type.
    /// </summary>
    public bool IsPlain { get; init; }

    /// <summary>
    /// Gets a value indicating whether the index has a collation of its own, not the one of its columns. A unique one can allow other values then.
    /// </summary>
    public bool HasOwnCollation { get; init; }

    /// <summary>
    /// Gets the names of the columns that are only included. SQL Server and PostgreSQL have them.
    /// </summary>
    public IReadOnlyList<string> IncludedColumns { get; init; } = [];

    /// <summary>
    /// Gets the condition of an index that has only a part of the rows, as the database reports it, or null. MySQL has none.
    /// </summary>
    public string? Condition { get; init; }
}
