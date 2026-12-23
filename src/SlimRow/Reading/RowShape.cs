// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace SlimRow.Reading;

/// <summary>
/// Says how the columns of a row belong to the result type.
/// </summary>
internal enum RowShape
{
    /// <summary>
    /// A class by the names of the columns, a tuple by their position, a dynamic row, or a single value.
    /// </summary>
    Row,

    /// <summary>
    /// A value or a tuple of values from the first columns. There can be more columns.
    /// </summary>
    FirstColumns,

    /// <summary>
    /// The same as <see cref="FirstColumns"/>, but the statement can also have no result.
    /// </summary>
    FirstColumnsIfAny,

    /// <summary>
    /// A tuple of entities. Each entity has all its columns, one entity behind the other.
    /// </summary>
    Entities
}
