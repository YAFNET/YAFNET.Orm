// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Linq;

using NUnit.Framework;

namespace SlimRow.Tests;

/// <summary>
/// What only SQL Server has.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.SqlServerFixtures))]
public class SqlServerTests(TestDriver driver) : DatabaseTest(driver)
{
    /// <summary>
    /// The server keeps a plan for each list of parameter types.
    /// </summary>
    [Test]
    public void One_Plan_For_All_Lengths()
    {
        // the plans of the other tests
        this.Db.Execute("ALTER DATABASE SCOPED CONFIGURATION CLEAR PROCEDURE_CACHE");

        for (var length = 1; length < 60; length++)
        {
            var name = new string('x', length);
            this.Db.Exists<User>(x => x.Name == name);
            this.Db.Insert(new Message { Text = name });
            this.Db.Insert(new Attachment { FileData = new byte[length] });
        }

        var plans = this.Db.Select<(string Text, int Uses)>(
            """
            SELECT t.text, p.usecounts FROM sys.dm_exec_cached_plans p
            CROSS APPLY sys.dm_exec_sql_text(p.plan_handle) t CROSS APPLY sys.dm_exec_plan_attributes(p.plan_handle) a
            WHERE a.attribute = 'dbid' AND CAST(a.value AS INT) = DB_ID() AND p.objtype = 'Prepared' AND t.text LIKE '%yaf[_]%'
            """);

        Assert.That(plans.Select(x => x.Uses), Is.EqualTo(new[] { 59, 59, 59 }), string.Join("\n", plans));
    }
}
