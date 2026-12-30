// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;

using MySqlConnector;

using YAF.Orm.MySql;

namespace YAF.Orm.Tests;

/// <summary>
/// MySQL or MariaDB.
/// </summary>
public sealed class MySqlDriver : ServerDriver
{
    private const string CreateDatabaseSql = "CREATE DATABASE `{0}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci";

    private const string LocalServer = "Server=127.0.0.1;Port={0};User ID=root;Password={1};AllowLoadLocalInfile=True";

    private MySqlDriver(string name, string variable, string image, string passwordVariable)
        : base(
            new ServerImage(
                name,
                variable,
                image,
                3306,
                passwordVariable,
                "--tmpfs /var/lib/mysql",
                LocalServer,
                CreateDatabaseSql,
                "DROP DATABASE `{0}`"),
            new ColumnTypes("INT NOT NULL AUTO_INCREMENT", "TINYINT(1)", "DATETIME", "CHAR(36)", "VARCHAR", "LONGTEXT", "BLOB", "DOUBLE"))
    {
    }

    public static MySqlDriver MySql { get; } = new("MySql", "YAFNET_ORM_MYSQL", "mysql:8.4 --local-infile=ON", "MYSQL_ROOT_PASSWORD");

    public static MySqlDriver MariaDb { get; } = new("MariaDb", "YAFNET_ORM_MARIADB", "mariadb:12.2", "MARIADB_ROOT_PASSWORD");

    public override int PreferredParameters => 1000;

    public override (string Change, string Read, string Value) SessionSetting { get; } =
        ("SET SESSION lock_wait_timeout = 1234", "SELECT @@SESSION.lock_wait_timeout", "1234");

    /// <summary>
    /// Gets a query that sleeps for each row. DO SLEEP(10) would give no error if it is stopped, see <see cref="MySqlTests"/>.
    /// </summary>
    public override string Sleep => "SELECT 1 FROM information_schema.ENGINES WHERE SLEEP(10) = 1";

    public override string SlowQuery => "SELECT COUNT(*) FROM information_schema.columns a, information_schema.columns b, information_schema.columns c";

    public override Dialect CreateDialect(DialectOptions options)
    {
        return new MySqlDialect(options);
    }

    public override DbConnection CreateConnection(string connectionString)
    {
        return new MySqlConnection(connectionString);
    }

    /// <summary>
    /// The type datetime has seconds.
    /// </summary>
    public override DateTime Round(DateTime date)
    {
        return date.AddTicks(-(date.Ticks % TimeSpan.TicksPerSecond));
    }

    private protected override string QuoteNames(string sql)
    {
        return sql.Replace('[', '`').Replace(']', '`');
    }
}
