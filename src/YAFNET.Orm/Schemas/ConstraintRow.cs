// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace YAF.Orm.Schemas;

/// <summary>
/// The columns of the result of <see cref="SchemaDialect.GetConstraintsQuery"/>: a row for each column of a constraint.
/// </summary>
public sealed class ConstraintRow
{
    /// <summary>
    /// Gets or sets the text that is the same in all rows of a constraint.
    /// </summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the name.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// Gets or sets the kind: p, u, f, c or d.
    /// </summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the name of the column.
    /// </summary>
    public string? ColumnName { get; set; }
}
