// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;

namespace SlimRow.Tests;

/// <summary>
/// A driver and a database for the tests that run with each of them.
/// </summary>
public abstract class TestDriver(string name)
{
    public string Name { get; } = name;

    /// <summary>
    /// Gets the number of parameters from which on an INSERT is split.
    /// </summary>
    public abstract int PreferredParameters { get; }

    /// <summary>
    /// Gets a value indicating whether a transaction can't go on after an error.
    /// </summary>
    public virtual bool AbortsTransactions => false;

    public abstract Dialect CreateDialect();

    /// <summary>
    /// Creates a connection without the library.
    /// </summary>
    public abstract DbConnection CreateConnection(string connectionString);

    /// <summary>
    /// Creates a database with the empty tables of the models.
    /// </summary>
    /// <returns>The connection string.</returns>
    public abstract string CreateDatabase();

    public virtual void DeleteDatabase(string connectionString)
    {
    }

    /// <summary>
    /// Gets a date as it is after it was stored.
    /// </summary>
    public virtual DateTime Round(DateTime date)
    {
        return date;
    }

    public override string ToString()
    {
        return this.Name;
    }
}
