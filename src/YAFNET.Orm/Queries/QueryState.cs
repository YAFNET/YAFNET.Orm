// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;

using YAF.Orm.Expressions;
using YAF.Orm.Text;

namespace YAF.Orm.Queries;

/// <summary>
/// The parts of a query. The parts themselves can't be changed, so a copy only copies the lists.
/// </summary>
internal sealed class QueryState(TableSource main)
{
    public TableSource Main => main;

    public List<JoinClause> Joins { get; private set; } = [];

    /// <summary>
    /// Gets or sets the condition, or null for all rows.
    /// </summary>
    public Operand? Where { get; set; }

    public List<SqlFragment> GroupBy { get; private set; } = [];

    public Operand? Having { get; set; }

    public List<OrderItem> OrderBy { get; private set; } = [];

    /// <summary>
    /// Gets or sets the selected columns, or null for all columns of the main table.
    /// </summary>
    public SelectClause? Select { get; set; }

    public bool IsDistinct { get; set; }

    public int Skip { get; set; }

    public int? Take { get; set; }

    public List<string> Tags { get; private set; } = [];

    /// <summary>
    /// Gets the queries that are added with UNION or UNION ALL, from left to right.
    /// </summary>
    public List<UnionClause> Unions { get; private set; } = [];

    public bool HasPaging => this.Skip > 0 || this.Take != null;

    public QueryState Clone()
    {
        var copy = (QueryState)this.MemberwiseClone();
        copy.Joins = [.. this.Joins];
        copy.GroupBy = [.. this.GroupBy];
        copy.OrderBy = [.. this.OrderBy];
        copy.Tags = [.. this.Tags];
        copy.Unions = [.. this.Unions];

        return copy;
    }
}
