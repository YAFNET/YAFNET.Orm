// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;

namespace SlimRow.Schemas;

/// <summary>
/// The options of the schema comparison.
/// </summary>
public sealed class SchemaDiffOptions
{
    /// <summary>
    /// Gets the names of tables that are not compared: the name in the database, or the one of the model. Upper and lower case are the same.
    /// </summary>
    public IReadOnlyCollection<string> IgnoreTables { get; init; } = [];
}
