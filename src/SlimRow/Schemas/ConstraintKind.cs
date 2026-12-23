// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace SlimRow.Schemas;

/// <summary>
/// The kinds of constraints.
/// </summary>
public enum ConstraintKind
{
    /// <summary>
    /// The primary key.
    /// </summary>
    PrimaryKey,

    /// <summary>
    /// A unique constraint.
    /// </summary>
    Unique,

    /// <summary>
    /// A foreign key.
    /// </summary>
    ForeignKey,

    /// <summary>
    /// A condition for the values.
    /// </summary>
    Check,

    /// <summary>
    /// A default value. Only in SQL Server it is a constraint with a name.
    /// </summary>
    Default
}
