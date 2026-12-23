// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;

namespace SlimRow.Schemas;

/// <summary>
/// A difference between a model and the database.
/// </summary>
/// <param name="Type">The type of the change.</param>
/// <param name="Table">The name of the table in the database.</param>
/// <param name="Name">The name of the table, column, constraint or index. An existing constraint has the name in the database here. SQLite does not report the names of constraints, there it is the list
/// of the columns.</param>
/// <param name="Description">The difference as a text.</param>
/// <param name="Columns">The names of the columns as the database has them. If there are none, as the model has them.</param>
/// <param name="Sql">The SQL that makes the change, several statements are separated by semicolons. It is null if the change needs more: in SQLite the
/// table has to be built again, in the other databases something that uses the column has to be removed first. It is also null for
/// <see cref="SchemaChangeType.IndexNotInModel"/>. The SQL can fail if the rows do not allow the change.</param>
public sealed record SchemaChange(
    SchemaChangeType Type,
    string Table,
    string Name,
    string Description,
    IReadOnlyList<string> Columns,
    string? Sql)
{
    /// <summary>
    /// Gets the type and the description.
    /// </summary>
    /// <returns>The text.</returns>
    public override string ToString()
    {
        return $"{this.Type}: {this.Description}";
    }
}
