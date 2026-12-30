// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;
using System.Data.SqlTypes;

using YAF.Orm.SqlServer;

namespace YAF.Orm.Tests;

/// <summary>
/// SQL Server. The dialect can have a newer version than the default, the server is always the same.
/// </summary>
public sealed class SqlServerDriver : ServerDriver
{
    private static readonly ServerImage Image = new(
        "SqlServer",
        "YAFNET_ORM_SQLSERVER",
        "mcr.microsoft.com/mssql/server:2025-latest",
        1433,
        "MSSQL_SA_PASSWORD",
        "--env ACCEPT_EULA=Y",
        "Server=127.0.0.1,{0};User ID=sa;Password={1};TrustServerCertificate=True",
        "CREATE DATABASE [{0}]",
        "ALTER DATABASE [{0}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{0}]");

    private static readonly ColumnTypes Types =
        new("INT IDENTITY(1, 1) NOT NULL", "BIT", "DATETIME", "UNIQUEIDENTIFIER", "NVARCHAR", "NVARCHAR(MAX)", "VARBINARY(MAX)", "FLOAT");

    private readonly SqlServerVersion version;

    public SqlServerDriver()
        : base(Image, Types)
    {
        this.version = new SqlServerDialect().Version;
    }

    public SqlServerDriver(SqlServerVersion version, SqlServerDriver other)
        : base("SqlServer_" + version, other)
    {
        this.version = version;
    }

    public override int PreferredParameters => 500;

    public override (string Change, string Read, string Value) SessionSetting { get; } =
        ("SET LOCK_TIMEOUT 1234", "SELECT @@LOCK_TIMEOUT", "1234");

    public override string Sleep => "WAITFOR DELAY '00:00:10'";

    public override string SlowQuery =>
        "SELECT COUNT_BIG(*) FROM sys.all_columns a CROSS JOIN sys.all_columns b CROSS JOIN sys.all_columns c WHERE a.name <> b.name + c.name";

    protected override string Schema => "dbo";

    public override Dialect CreateDialect(DialectOptions options)
    {
        return new SqlServerDialect(options) { Version = this.version };
    }

    public override DbConnection CreateConnection(string connectionString)
    {
#if NET481
        return new System.Data.SqlClient.SqlConnection(connectionString);
#else
        return new Microsoft.Data.SqlClient.SqlConnection(connectionString);
#endif
    }

    /// <summary>
    /// The type datetime has 300 ticks in a second.
    /// </summary>
    public override DateTime Round(DateTime date)
    {
        return DateTime.SpecifyKind(new SqlDateTime(date).Value, date.Kind);
    }
}
