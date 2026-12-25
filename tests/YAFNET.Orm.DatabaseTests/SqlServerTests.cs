// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

using YAF.Orm.Migrations;

namespace YAF.Orm.Tests;

/// <summary>
/// What only SQL Server has.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.SqlServerFixtures))]
public class SqlServerTests(TestDriver driver) : DatabaseTest(driver)
{
    private const string EndTransaction = "SELECT CAST('x' AS INT)";

    /// <summary>
    /// The server rolls back the transaction after some errors. A command after it would be saved at once.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task No_Command_Runs_After_The_Server_Ended_The_Transaction(bool isAsync)
    {
        using (var transaction = this.Db.BeginTransaction())
        {
            this.Db.Insert(NewUser("a"));
            Assert.That(() => this.Db.Execute(EndTransaction), Throws.InstanceOf<DbException>());

            if (isAsync)
            {
                Assert.That(async () => await this.Db.InsertAsync(NewUser("b")), Throws.InvalidOperationException.With.InnerException.InstanceOf<DbException>());
                Assert.That(async () => await this.Db.InsertAllAsync([NewUser("c"), NewUser("d")]), Throws.InvalidOperationException);
                Assert.That(async () => await transaction.CommitAsync(), Throws.InvalidOperationException.With.InnerException.InstanceOf<DbException>());
            }
            else
            {
                Assert.That(() => this.Db.Insert(NewUser("b")), Throws.InvalidOperationException.With.InnerException.InstanceOf<DbException>());
                Assert.That(() => this.Db.InsertAll([NewUser("c"), NewUser("d")]), Throws.InvalidOperationException);
                Assert.That(() => transaction.Commit(), Throws.InvalidOperationException.With.InnerException.InstanceOf<DbException>());
            }
        }

        Assert.That(await this.Db.CountAsync<User>(), Is.Zero);
        this.Db.Insert(NewUser("e"));
        Assert.That(this.Db.Count<User>(), Is.EqualTo(1));
    }

    [Test]
    public void A_Migration_Without_Its_Transaction_Is_Not_Completed()
    {
        var migrator = new Migrator(this.Database, typeof(MigrationThatGoesOn));

        for (var i = 0; i < 2; i++)
        {
            Assert.That(migrator.Run().IsSuccess, Is.False);
            Assert.That(this.Db.Select<MigrationRecord>().Select(row => row.CompletedDate), Is.EqualTo(new DateTime?[] { null }));
            Assert.That(this.Db.Count<User>(), Is.Zero);
        }
    }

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

    private class MigrationThatGoesOn : MigrationBase
    {
        public override void Up()
        {
            this.Db.Insert(NewUser("a"));

            try
            {
                this.Db.Execute(EndTransaction);
            }
            catch (DbException)
            {
                // the step is not important
            }
        }
    }
}
