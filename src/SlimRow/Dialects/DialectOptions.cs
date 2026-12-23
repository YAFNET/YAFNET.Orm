// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace SlimRow;

/// <summary>
/// The options of a dialect.
/// </summary>
public sealed class DialectOptions
{
    /// <summary>
    /// Gets the strategy for the names in the database. The default uses the names of the models.
    /// </summary>
    public NamingStrategy Naming { get; init; } = new();
}
