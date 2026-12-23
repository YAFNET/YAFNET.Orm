// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace SlimRow.Schemas;

/// <summary>
/// The name of a table, view or function in the database.
/// </summary>
/// <param name="Schema">The schema, or null for the default schema of the connection.</param>
/// <param name="Name">The name, not quoted.</param>
public sealed record ObjectName(string? Schema, string Name)
{
    /// <inheritdoc />
    public override string ToString()
    {
        return this.Name;
    }
}
