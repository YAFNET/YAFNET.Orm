// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

#if !NET481
extern alias MicrosoftDriver;
#endif

using System;
using System.Collections.Generic;
using System.Data.Common;

using NUnit.Framework;

namespace SlimRow.Tests;

/// <summary>
/// One of the SQLite drivers. .NET Framework has only System.Data.SQLite.
/// </summary>
public sealed class Driver
{
    private readonly Func<DialectOptions, Dialect> createDialect;

    private readonly Func<string, DbConnection> createConnection;

    private readonly Action clearPool;

    private Driver(string name, Func<DialectOptions, Dialect> createDialect, Func<string, DbConnection> createConnection, Action clearPool)
    {
        this.Name = name;
        this.createDialect = createDialect;
        this.createConnection = createConnection;
        this.clearPool = clearPool;
    }

    public static IReadOnlyList<Driver> All { get; } =
    [
        new(
            "SystemDataSqlite",
            options => new Sqlite.SqliteDialect(options),
            text => new System.Data.SQLite.SQLiteConnection(text),
            System.Data.SQLite.SQLiteConnection.ClearAllPools),
#if !NET481
        new(
            "MicrosoftDataSqlite",
            options => new MicrosoftDriver::SlimRow.Sqlite.SqliteDialect(options),
            text => new Microsoft.Data.Sqlite.SqliteConnection(text),
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools)
#endif
    ];

    public string Name { get; }

    public static IEnumerable<TestFixtureData> Fixtures()
    {
        foreach (var driver in All)
        {
            yield return new TestFixtureData(driver).SetArgDisplayNames(driver.Name);
        }
    }

    public Dialect CreateDialect()
    {
        return this.createDialect(new DialectOptions { Naming = new TestNaming(null) });
    }

    /// <summary>
    /// Creates a connection without the library.
    /// </summary>
    public DbConnection CreateConnection(string connectionString)
    {
        return this.createConnection(connectionString);
    }

    /// <summary>
    /// Closes the files.
    /// </summary>
    public void ClearPool()
    {
        this.clearPool();
    }

    public override string ToString()
    {
        return this.Name;
    }
}
