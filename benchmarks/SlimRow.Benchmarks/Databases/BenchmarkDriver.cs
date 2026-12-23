// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

#if !NET481
extern alias MicrosoftDriver;
#endif

using System;
using System.Data.Common;

using SlimRow.Sqlite;
using SlimRow.SqlServer;

namespace SlimRow.Benchmarks;

/// <summary>
/// Creates the connections of the drivers and the dialects that belong to them.
/// </summary>
internal static class BenchmarkDriver
{
    private const string InMemory = "Data Source=:memory:";

    /// <summary>
    /// Opens a connection. SQLite has a new database with tables and rows in it, the server has them already.
    /// </summary>
    public static DbConnection Open(BenchmarkDatabase database)
    {
        var connection = Create(database, database == BenchmarkDatabase.SqlServer ? SqlServerContainer.ConnectionString : InMemory);
        connection.Open();

        if (database != BenchmarkDatabase.SqlServer)
        {
            BenchmarkTables.Create(connection, true);
        }

        return connection;
    }

    public static DbConnection Create(BenchmarkDatabase database, string connectionString)
    {
        return database switch
        {
#if NET481
            BenchmarkDatabase.SqlServer => new System.Data.SqlClient.SqlConnection(connectionString),
#else
            BenchmarkDatabase.SqlServer => new Microsoft.Data.SqlClient.SqlConnection(connectionString),
            BenchmarkDatabase.MicrosoftDataSqlite => new Microsoft.Data.Sqlite.SqliteConnection(connectionString),
#endif
            BenchmarkDatabase.SystemDataSqlite => new System.Data.SQLite.SQLiteConnection(connectionString),
            _ => throw new NotSupportedException($"{database} has no driver on this framework.")
        };
    }

    public static Dialect CreateDialect(BenchmarkDatabase database)
    {
        return database switch
        {
            BenchmarkDatabase.SqlServer => new SqlServerDialect(),
#if !NET481
            BenchmarkDatabase.MicrosoftDataSqlite => new MicrosoftDriver::SlimRow.Sqlite.SqliteDialect(),
#endif
            _ => new SqliteDialect()
        };
    }
}
