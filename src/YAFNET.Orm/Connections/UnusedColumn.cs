// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

namespace YAF.Orm;

/// <summary>
/// A column of a result whose value is lost, because no property of the class takes it. See <see cref="Database.OnUnusedColumn"/>.
/// </summary>
/// <param name="ResultType">The class that is read.</param>
/// <param name="Name">The name of the column in the result.</param>
/// <param name="Sql">The SQL of the command, without the values of the parameters.</param>
public sealed record UnusedColumn(Type ResultType, string Name, string Sql)
{
    /// <summary>
    /// Gets a text for an exception or a log.
    /// </summary>
    /// <returns>The text.</returns>
    public override string ToString()
    {
        return $"No property of {this.ResultType} takes the column '{this.Name}': {this.Sql}";
    }
}
