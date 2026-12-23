// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

using SlimRow.MySql;
using SlimRow.PostgreSQL;
using SlimRow.Sqlite;
using SlimRow.SqlServer;

namespace SlimRow.Tests;

/// <summary>
/// The naming of YAF: a prefix for the tables, and a schema on SQL Server.
/// </summary>
public class TestNaming(string? schema) : NamingStrategy
{
    public string Prefix { get; set; } = "yaf_";

    public override string GetTableName(string name)
    {
        return name == "UserRole" ? name : this.Prefix + name;
    }

    public override string? GetSchema(string tableName)
    {
        return schema;
    }
}

internal static class Check
{
    public static readonly Dialect SqlServer = new SqlServerDialect(new DialectOptions { Naming = new TestNaming("dbo") });

    public static readonly Dialect MySql = new MySqlDialect(new DialectOptions { Naming = new TestNaming(null) });

    public static readonly Dialect PostgreSql = new PostgreSqlDialect(new DialectOptions { Naming = new TestNaming(null) });

    public static readonly Dialect Sqlite = new SqliteDialect(new DialectOptions { Naming = new TestNaming(null) });

    public static readonly Dialect[] All = [SqlServer, MySql, PostgreSql, Sqlite];

    /// <summary>
    /// Compares the SQL of all databases. The expected text has the names in brackets and [dbo] for the schema, both are changed to the form of
    /// the database. A database with other SQL has its own text.
    /// </summary>
    public static void Sql(
        Func<Dialect, string> build,
        string expected,
        string? sqlServer = null,
        string? mySql = null,
        string? postgreSql = null,
        string? sqlite = null)
    {
        Assert.Multiple(() =>
        {
            Assert.That(build(SqlServer), Is.EqualTo(sqlServer ?? expected), "SQL Server");
            Assert.That(build(MySql), Is.EqualTo(Quote(mySql ?? expected, '`')), "MySQL");
            Assert.That(build(PostgreSql), Is.EqualTo(Quote(postgreSql ?? expected, '"')), "PostgreSQL");
            Assert.That(build(Sqlite), Is.EqualTo(Quote(sqlite ?? expected, '"')), "SQLite");
        });
    }

    /// <summary>
    /// Compares the condition of a query for users.
    /// </summary>
    public static void Where(
        Func<Query<User>, Query<User>> add,
        string expected,
        string? sqlServer = null,
        string? mySql = null,
        string? postgreSql = null,
        string? sqlite = null)
    {
        Sql(
            dialect =>
            {
                var text = add(dialect.From<User>()).Select("1").ToSql().Text;

                return text.Substring(text.IndexOf(" WHERE ", StringComparison.Ordinal) + 7).Replace(dialect.QuoteName("yaf_User") + ".", string.Empty);
            },
            expected,
            sqlServer,
            mySql,
            postgreSql,
            sqlite);
    }

    /// <summary>
    /// The number of parameters from which on the integers of a list are numbers and an INSERT is split.
    /// </summary>
    public static int PreferredParameters(Dialect dialect)
    {
        return dialect.Kind == DatabaseKind.Sqlite ? 300 : dialect.MaxParameters;
    }

    public static object?[] Values(SqlStatement statement)
    {
        return [.. statement.Parameters.Select(parameter => parameter.Value)];
    }

    public static IEnumerable<TestCaseData> Dialects()
    {
        return All.Select(dialect => new TestCaseData(dialect).SetArgDisplayNames(dialect.Kind.ToString()));
    }

    private static string Quote(string sql, char quote)
    {
        return sql.Replace("[dbo].", string.Empty).Replace('[', quote).Replace(']', quote);
    }
}
