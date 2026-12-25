// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Linq;

namespace YAF.Orm.Schemas;

/// <summary>
/// Decides which index of the database can be replaced by one of the model.
/// </summary>
internal static class IndexMatch
{
    /// <summary>
    /// Checks if an index of the database does the same under another name. An index of a key or a constraint, or one with a condition,
    /// included columns or a collation of its own, is never replaced.
    /// </summary>
    public static bool CanReplace(SchemaDialect dialect, IndexDefinition index, IndexInfo known)
    {
        return IsFree(known)
               && !known.HasOwnCollation
               && !dialect.NameComparer.Equals(known.Name, index.Name)
               && IsEqual(dialect, index, known);
    }

    public static bool IsEqual(SchemaDialect dialect, IndexDefinition index, IndexInfo known)
    {
        return known.IsUnique == index.IsUnique && known.Columns.SequenceEqual(index.Columns, dialect.NameComparer);
    }

    public static bool IsFree(IndexInfo known)
    {
        return known is { IsPlain: true, IsPrimaryKey: false, IsConstraint: false };
    }
}
