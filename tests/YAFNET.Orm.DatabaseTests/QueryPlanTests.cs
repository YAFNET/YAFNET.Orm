// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

namespace YAF.Orm.Tests;

/// <summary>
/// The type of a parameter fits to the column, so the server can use its index.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class QueryPlanTests(TestDriver driver) : DatabaseTest(driver)
{
    private static readonly DateTime Date = Start.AddHours(7);

    [SetUp]
    public void AddRows()
    {
        // with a few rows only an index is not worth it
        this.Db.BulkInsert(Enumerable.Range(1, 5000).Select(i => new User { Name = "User" + i, Joined = Start.AddHours(i), ProviderKey = Guid.NewGuid() }));
        this.Db.BulkInsert(Enumerable.Range(1, 5000).Select(i => new Role { Id = new Guid(i, 0, 0, new byte[8]) }));

        if (this.Db.Dialect.Kind != DatabaseKind.SqlServer)
        {
            this.Db.Execute(this.Quote(this.Db.Dialect.Kind == DatabaseKind.PostgreSql ? "ANALYZE yaf_User" : "ANALYZE TABLE yaf_User"));
        }
    }

    [Test]
    public void An_Index_Is_Used()
    {
        var key = new Guid(7, 0, 0, new byte[8]);

        Assert.Multiple(() =>
        {
            this.UsesIndex("idx_user_name", () => this.Db.Select<User>(x => x.Name == "User7"));
            this.UsesIndex("idx_user_name", () => this.Db.Select<User>(x => Sql.In(x.Name, new[] { "User7", "User8" })));
            this.UsesIndex("idx_user_joined", () => this.Db.Select<User>(x => x.Joined == Date));
            this.UsesIndex("idx_user_joined", () => this.Db.Select<User>(x => x.Joined > Date && x.Joined < Date.AddHours(3)));
            this.UsesIndex(null, () => this.Db.Select<User>(x => x.ID == 7));
            this.UsesIndex(null, () => this.Db.SelectByIds<User>(new[] { 7L, 8L }));
            this.UsesIndex(null, () => this.Db.SingleById<Role>(key));

            if (this.Db.Dialect.Kind == DatabaseKind.SqlServer)
            {
                // the newest version has a query for the list
                this.UsesIndex(null, () => this.Db.SelectByIds<User>(Enumerable.Range(1, 150).Select(i => (long)i)));
            }
        });
    }

    /// <summary>
    /// Runs a query and looks at its plan. Without a name it has to be the index of the primary key.
    /// </summary>
    private void UsesIndex(string? index, Action run)
    {
        var plans = this.Db.Dialect.Kind == DatabaseKind.SqlServer ? this.ExplainSqlServer(run) : this.Explain(run);

        switch (this.Db.Dialect.Kind)
        {
            case DatabaseKind.SqlServer:
                Assert.That(plans, Does.Contain("Seek").And.Not.Contain("PlanAffectingConvert").And.Not.Contain("\"Table Scan\"").And.Not.Contain("Index Scan"));
                Assert.That(plans, Does.Contain(index ?? "PK_"));
                break;
            case DatabaseKind.PostgreSql:
                Assert.That(plans, Does.Contain("Index Cond").And.Contain(index ?? "_pkey").And.Not.Contain("Seq Scan"));
                break;
            default:
                Assert.That(plans, Does.Contain("|" + (index ?? "PRIMARY") + "|").And.Not.Contain("|ALL|"));
                break;
        }
    }

    private string ExplainSqlServer(Action run)
    {
        var text = string.Empty;
        this.Db.BeforeExecute = command => text = command.CommandText;
        run();
        this.Db.BeforeExecute = null;

        return this.Db.Column<string>(
            """
            SELECT CAST(q.query_plan AS NVARCHAR(MAX)) FROM sys.dm_exec_cached_plans p
            CROSS APPLY sys.dm_exec_sql_text(p.plan_handle) t CROSS APPLY sys.dm_exec_query_plan(p.plan_handle) q
            WHERE q.dbid = DB_ID() AND RIGHT(t.text, LEN(@text)) = @text ORDER BY p.usecounts
            """,
            new { text }).First();
    }

    /// <summary>
    /// Runs the same command with EXPLAIN, so the parameters have their types.
    /// </summary>
    private string Explain(Action run)
    {
        var lines = new List<string>();
        this.Db.BeforeExecute = command =>
        {
            var before = command.CommandText;
            command.CommandText = "EXPLAIN " + before;

            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    lines.Add("|" + string.Join("|", Enumerable.Range(0, reader.FieldCount).Select(i => reader.GetValue(i))) + "|");
                }
            }

            command.CommandText = before;
        };

        run();
        this.Db.BeforeExecute = null;

        return string.Join("\n", lines);
    }
}
