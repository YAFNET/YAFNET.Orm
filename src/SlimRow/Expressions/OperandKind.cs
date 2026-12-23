// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace SlimRow.Expressions;

/// <summary>
/// The kinds of a translated expression. SQL Server does not accept a value where it needs a condition, and the other way round.
/// </summary>
internal enum OperandKind
{
    /// <summary>
    /// A value that is known, it becomes a parameter.
    /// </summary>
    Constant,

    /// <summary>
    /// SQL with a value.
    /// </summary>
    Value,

    /// <summary>
    /// SQL that is true or false.
    /// </summary>
    Condition,

    /// <summary>
    /// SQL from the application.
    /// </summary>
    Text
}
