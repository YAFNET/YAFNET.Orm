// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;

using NUnit.Framework;

using YAF.Orm.SqlServer;

namespace YAF.Orm.Tests;

/// <summary>
/// The drivers of this project.
/// </summary>
public static class Drivers
{
    public static SqlServerDriver SqlServer { get; } = new();

    /// <summary>
    /// Gets the same server with the SQL of the newest version.
    /// </summary>
    public static SqlServerDriver NewSqlServer { get; } = new(SqlServerVersion.Sql2025, SqlServer);

    public static PostgreSqlDriver PostgreSql { get; } = new();

    public static IReadOnlyList<ServerDriver> All { get; } = [SqlServer, NewSqlServer, MySqlDriver.MySql, MySqlDriver.MariaDb, PostgreSql];

    public static IEnumerable<TestFixtureData> Fixtures()
    {
        foreach (var driver in All)
        {
            yield return new TestFixtureData(driver).SetArgDisplayNames(driver.Name);
        }
    }

    public static IEnumerable<TestFixtureData> SqlServerFixtures()
    {
        yield return new TestFixtureData(SqlServer).SetArgDisplayNames(SqlServer.Name);
        yield return new TestFixtureData(NewSqlServer).SetArgDisplayNames(NewSqlServer.Name);
    }

    public static IEnumerable<TestFixtureData> PostgreSqlFixtures()
    {
        yield return new TestFixtureData(PostgreSql).SetArgDisplayNames(PostgreSql.Name);
    }

    /// <summary>
    /// Gets MySQL and MariaDB.
    /// </summary>
    public static IEnumerable<TestFixtureData> MySqlFixtures()
    {
        yield return new TestFixtureData(MySqlDriver.MySql).SetArgDisplayNames(MySqlDriver.MySql.Name);
        yield return new TestFixtureData(MySqlDriver.MariaDb).SetArgDisplayNames(MySqlDriver.MariaDb.Name);
    }
}
