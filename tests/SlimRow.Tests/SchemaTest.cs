// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

using NUnit.Framework;

namespace SlimRow.Tests;

/// <summary>
/// A test with an empty database of its own.
/// </summary>
public abstract class SchemaTest(TestDriver driver)
{
    private static readonly MethodInfo CreateTableMethod = typeof(ConnectionExtensions).GetMethod(nameof(ConnectionExtensions.CreateTable))!;

    protected TestDriver Driver { get; } = driver;

    protected string ConnectionString { get; private set; } = string.Empty;

    protected Database Database { get; private set; } = null!;

    protected DatabaseConnection Db { get; private set; } = null!;

    protected DatabaseKind Kind => this.Database.Dialect.Kind;

    /// <summary>
    /// Gets a value indicating whether columns and constraints of a table can be changed.
    /// </summary>
    protected bool CanAlterTables => this.Kind != DatabaseKind.Sqlite;

    /// <summary>
    /// Gets the SQL of the commands of <see cref="Db"/> since the start of the test.
    /// </summary>
    protected List<string> Commands { get; } = [];

    [SetUp]
    public void CreateDatabase()
    {
        this.ConnectionString = this.Driver.CreateEmptyDatabase();
        this.Database = new Database(this.Driver.CreateDialect(), this.ConnectionString);
        this.Db = this.Database.Open();
        this.Commands.Clear();
        this.Db.BeforeExecute = command => this.Commands.Add(command.CommandText);
    }

    [TearDown]
    public void DeleteDatabase()
    {
        // null if the database is not available
        if (this.Db != null)
        {
            this.Db.Dispose();
            this.Driver.DeleteEmptyDatabase(this.ConnectionString);
            this.Db = null!;
        }
    }

    protected static void CreateTable(DatabaseConnection db, Type type)
    {
        CreateTableMethod.MakeGenericMethod(type).Invoke(null, [db]);
    }

    /// <summary>
    /// Creates a table that is a little different from its model. In the changes &lt;Name&gt; is a quoted name; the first text is a regular
    /// expression.
    /// </summary>
    protected void CreateChanged<T>(params (string Before, string After)[] changes)
    {
        var sql = this.Database.Dialect.Schema.GetCreateTableSql<T>();

        foreach (var (before, after) in changes)
        {
            var changed = Regex.Replace(
                sql,
                Regex.Replace(before, "<(\\w+)>", match => Regex.Escape(this.Database.Dialect.QuoteName(match.Groups[1].Value))),
                Regex.Replace(after, "<(\\w+)>", match => this.Database.Dialect.QuoteName(match.Groups[1].Value)));
            Assert.That(changed == sql, Is.False, $"The SQL does not contain {before}.");
            sql = changed;
        }

        this.Db.Execute(sql);
    }

    /// <summary>
    /// Runs a statement whose names are in brackets.
    /// </summary>
    protected void Run(string sql)
    {
        this.Db.Execute(this.QuoteBrackets(sql));
    }

    /// <summary>
    /// Changes the brackets to the quotes of the database.
    /// </summary>
    protected string QuoteBrackets(string sql)
    {
        return this.Kind switch
        {
            DatabaseKind.SqlServer => sql,
            DatabaseKind.MySql => sql.Replace('[', '`').Replace(']', '`'),
            _ => sql.Replace('[', '"').Replace(']', '"')
        };
    }

    /// <summary>
    /// Selects the value for the database.
    /// </summary>
    protected T Select<T>(T sqlServer, T mySql, T postgreSql, T sqlite)
    {
        return this.Kind switch
        {
            DatabaseKind.SqlServer => sqlServer,
            DatabaseKind.MySql => mySql,
            DatabaseKind.PostgreSql => postgreSql,
            _ => sqlite
        };
    }

    /// <summary>
    /// Gets the differences as texts.
    /// </summary>
    protected string[] Diff(params Type[] types)
    {
        return [.. this.Db.GetSchemaDiff(types).Select(change => change.ToString())];
    }

    protected DbConnection OpenRaw()
    {
        var connection = this.Driver.CreateConnection(this.ConnectionString);
        connection.Open();

        return connection;
    }
}
