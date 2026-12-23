// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace SlimRow.Models;

/// <summary>
/// An index on one column.
/// </summary>
public sealed class IndexModel
{
    internal IndexModel(ColumnModel column, bool isUnique, bool isNonClustered)
    {
        this.Column = column;
        this.IsUnique = isUnique;
        this.IsNonClustered = isNonClustered;
    }

    /// <summary>
    /// Gets the column.
    /// </summary>
    public ColumnModel Column { get; }

    /// <summary>
    /// Gets a value indicating whether the index is unique.
    /// </summary>
    public bool IsUnique { get; }

    /// <summary>
    /// Gets a value indicating whether the index is explicitly not clustered. Only SQL Server uses it.
    /// </summary>
    public bool IsNonClustered { get; }
}
