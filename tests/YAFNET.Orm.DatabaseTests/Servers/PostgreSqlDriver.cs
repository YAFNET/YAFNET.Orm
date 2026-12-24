// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;

using Npgsql;

using YAF.Orm.PostgreSQL;

namespace YAF.Orm.Tests;

public sealed class PostgreSqlDriver() : ServerDriver(
    new ServerImage(
        "PostgreSql",
        "YAFNET_ORM_POSTGRESQL",
        "postgres:18-alpine",
        5432,
        "POSTGRES_PASSWORD",
        "--tmpfs /var/lib/postgresql",
        "Host=127.0.0.1;Port={0};Username=postgres;Password={1}",
        "CREATE DATABASE \"{0}\"",
        "DROP DATABASE \"{0}\" WITH (FORCE)"),
    new ColumnTypes("SERIAL", "BOOLEAN", "TIMESTAMP", "UUID", "VARCHAR", "TEXT", "BYTEA", "DOUBLE PRECISION"))
{
    public override int PreferredParameters => 1000;

    public override (string Change, string Read, string Value) SessionSetting { get; } =
        ("SET lock_timeout = 1234", "SELECT setting FROM pg_settings WHERE name = 'lock_timeout'", "1234");

    public override bool AbortsTransactions => true;

    public override string Sleep => "SELECT pg_sleep(10)";

    public override string SlowQuery => "SELECT COUNT(*) FROM generate_series(1, 1000000000)";

    public override Dialect CreateDialect(DialectOptions options)
    {
        return new PostgreSqlDialect(options);
    }

    public override DbConnection CreateConnection(string connectionString)
    {
        return new NpgsqlConnection(connectionString);
    }

    /// <summary>
    /// The type timestamp has microseconds.
    /// </summary>
    public override DateTime Round(DateTime date)
    {
        return date.AddTicks(-(date.Ticks % 10));
    }

    private protected override string QuoteNames(string sql)
    {
        return sql.Replace('[', '"').Replace(']', '"');
    }
}
