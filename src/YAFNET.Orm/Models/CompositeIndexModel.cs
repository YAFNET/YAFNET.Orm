// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;

namespace YAF.Orm.Models;

/// <summary>
/// An index on several columns.
/// </summary>
public sealed class CompositeIndexModel
{
    internal CompositeIndexModel(IReadOnlyList<ColumnModel> columns, bool isUnique)
    {
        this.Columns = columns;
        this.IsUnique = isUnique;
    }

    /// <summary>
    /// Gets the columns in the order of the index.
    /// </summary>
    public IReadOnlyList<ColumnModel> Columns { get; }

    /// <summary>
    /// Gets a value indicating whether the index is unique.
    /// </summary>
    public bool IsUnique { get; }
}
