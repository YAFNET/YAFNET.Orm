// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

#if !NET481
extern alias MicrosoftDriver;
#endif

using System;
using System.Data.Common;
using System.IO;

namespace SlimRow.Tests;

/// <summary>
/// One of the SQLite drivers with a new file for each test. .NET Framework has only System.Data.SQLite.
/// </summary>
public sealed class SqliteDriver : TestDriver
{
    private readonly Func<DialectOptions, Dialect> createDialect;

    private readonly Func<string, DbConnection> createConnection;

    private readonly Action clearPool;

    private SqliteDriver(string name, Func<DialectOptions, Dialect> createDialect, Func<string, DbConnection> createConnection, Action clearPool)
        : base(name)
    {
        this.createDialect = createDialect;
        this.createConnection = createConnection;
        this.clearPool = clearPool;
    }

    public static SqliteDriver SystemData { get; } = new(
        "SystemDataSqlite",
        options => new Sqlite.SqliteDialect(options),
        text => new System.Data.SQLite.SQLiteConnection(text),
        System.Data.SQLite.SQLiteConnection.ClearAllPools);

#if !NET481

    public static SqliteDriver MicrosoftData { get; } = new(
        "MicrosoftDataSqlite",
        options => new MicrosoftDriver::SlimRow.Sqlite.SqliteDialect(options),
        text => new Microsoft.Data.Sqlite.SqliteConnection(text),
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools);

#endif

    public override int PreferredParameters => 300;

    public override (string Change, string Read, string Value) SessionSetting { get; } = ("PRAGMA synchronous = NORMAL", "PRAGMA synchronous", "1");

    public override Dialect CreateDialect(DialectOptions options)
    {
        return this.createDialect(options);
    }

    public override DbConnection CreateConnection(string connectionString)
    {
        return this.createConnection(connectionString);
    }

    public override string CreateDatabase()
    {
        var connectionString = this.CreateEmptyDatabase();
        using var db = new Database(this.CreateDialect(), connectionString).Open();
        db.Execute("PRAGMA synchronous = OFF");
        db.Execute(TestSchema.Sql);

        return connectionString;
    }

    public override string CreateEmptyDatabase()
    {
        return $"Data Source={Path.Combine(Path.GetTempPath(), $"SlimRow-{Guid.NewGuid():N}.db")};Foreign Keys=False";
    }

    public override void DeleteEmptyDatabase(string connectionString)
    {
        this.DeleteDatabase(connectionString);
    }

    /// <summary>
    /// The file can't be deleted if a command or a reader is still open.
    /// </summary>
    public override void DeleteDatabase(string connectionString)
    {
        this.ClearPool();
        File.Delete((string)new DbConnectionStringBuilder { ConnectionString = connectionString }["Data Source"]);
    }

    /// <summary>
    /// Closes the files.
    /// </summary>
    public void ClearPool()
    {
        this.clearPool();
    }
}
