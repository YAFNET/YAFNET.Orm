// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace YAF.Orm;

/// <summary>
/// The options of a dialect.
/// </summary>
public sealed class DialectOptions
{
    /// <summary>
    /// Gets the strategy for the names in the database. The default uses the names of the models.
    /// </summary>
    public NamingStrategy Naming { get; init; } = new();

    /// <summary>
    /// Gets the way dates are stored and read. The default is UTC.
    /// </summary>
    public DateStyle DateStyle { get; init; }
}
