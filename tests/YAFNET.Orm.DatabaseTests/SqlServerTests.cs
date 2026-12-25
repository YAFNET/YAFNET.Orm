// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

using YAF.Orm.Attributes;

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
    /// With NOCOUNT the server does not report the number of rows.
    /// </summary>
    [Test]
    public async Task Upsert_With_Nocount()
    {
        this.Db.Execute("SET NOCOUNT ON");
        var user = NewUser("a");

        Assert.That(this.Db.Upsert(user), Is.True);
        user.ID = 1;
        user.Name = "b";
        Assert.That(this.Db.Upsert(user), Is.False);
        Assert.That(await this.Db.UpsertAsync(user), Is.False);
        Assert.That(this.Db.Upsert(user, x => x.Name == "b"), Is.False);
        Assert.That(await this.Db.UpsertAsync(user, x => x.Name == "nobody"), Is.True);
        Assert.That(this.Db.Select<User>().Select(x => x.Name), Is.EqualTo(new[] { "b", "b" }));

        await this.CheckUpsertByKey();
    }

    /// <summary>
    /// The rows a trigger changes are not the rows of the UPDATE, and a trigger can have a result of its own.
    /// </summary>
    [TestCase("UPDATE Stat SET N = N + 1")]
    [TestCase("INSERT INTO Stat SELECT 1 FROM inserted")]
    [TestCase("SET NOCOUNT ON; UPDATE Stat SET N = N + 1")]
    [TestCase("UPDATE Stat SET N = N + 1; SELECT 0 AS N")]
    public async Task Upsert_With_A_Trigger(string action)
    {
        this.Db.Execute("CREATE TABLE Stat (N INT NOT NULL); INSERT INTO Stat VALUES (0)");
        this.Db.Execute($"CREATE TRIGGER TR_Stat ON yaf_UserForum AFTER UPDATE AS BEGIN {action}; END");

        try
        {
            await this.CheckUpsertByKey();
        }
        finally
        {
            this.Db.Execute("DROP TRIGGER TR_Stat; DROP TABLE Stat");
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

    private async Task CheckUpsertByKey()
    {
        var access = new UserForum { UserID = 1, ForumID = 1, AccessMaskID = 1 };

        Assert.That(this.Db.Upsert(access), Is.True);
        Assert.That(await this.Db.UpsertAsync(new UserForum { UserID = 2, ForumID = 2, AccessMaskID = 2 }), Is.True);
        access.AccessMaskID = 7;
        Assert.That(this.Db.Upsert(access), Is.False);
        Assert.That(await this.Db.UpsertAsync(access), Is.False);
        Assert.That(this.Db.Select<UserForum>().OrderBy(x => x.UserID).Select(x => (x.UserID, x.AccessMaskID)), Is.EqualTo(new[] { (1, 7), (2, 2) }));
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

    /// <summary>
    /// The server gives the result fewer decimal places if a parameter has more digits than its value needs.
    /// </summary>
    [Test]
    public void Decimals_Keep_Their_Places()
    {
        this.Db.DropTable<Rate>();
        this.Db.CreateTable<Rate>();
        this.Db.BulkInsert([
            new Rate { ID = 1, Value = 5 }, new Rate { ID = 2, Value = 1.0123456789m, Factor = 1.234567m }, new Rate { ID = 3, Value = 2.5m },
            new Rate { ID = 4, Value = 1234567890123456789012345678m }]);

        // the driver of .NET Framework can't read the last one
        Assert.That(this.Db.Column<decimal>(this.Db.From<Rate>().Where(x => x.ID < 4).OrderBy(x => x.ID).Select(x => x.Value)), Is.EqualTo(new[] { 5m, 1.0123456789m, 2.5m }));
        Assert.That(this.Db.Count<Rate>(x => x.Value == 1234567890123456789012345678m), Is.EqualTo(1));
        Assert.That(this.Db.Scalar<Rate, decimal>(x => x.Factor * 1.234m, x => x.ID == 2), Is.EqualTo(1.523455678m));
        this.Db.UpdateAdd(() => new Rate { Value = 1 }, x => x.ID == 2);
        Assert.That(this.Db.SingleById<Rate>(2)!.Value, Is.EqualTo(2.0123456789m));
        Assert.That(this.Db.Count<Rate>(x => x.Value == 0.0000000001m), Is.Zero);
    }

    private class Rate
    {
        [PrimaryKey]
        public int ID { get; set; }

        public decimal Value { get; set; }

        [ColumnType(DatabaseKind.SqlServer, "DECIMAL(18,6)")]
        public decimal Factor { get; set; }
    }

    /// <summary>
    /// In a complete text the parameters keep their names: they can be the ones of a procedure, and others can be variables.
    /// </summary>
    [Test]
    public void Parameters_Of_A_Text_Keep_Their_Names()
    {
        this.Db.Execute("CREATE PROCEDURE #Double @Number INT AS SELECT @Number * 2");

        Assert.That(this.Db.Scalar<int>("EXEC #Double @Number = @number", new { Number = 20 }), Is.EqualTo(40));
        Assert.That(this.Db.Scalar<int>("DECLARE @p0 INT = 1; SELECT @p0 + @id", new { id = 5 }), Is.EqualTo(6));
        Assert.That(() => this.Db.Scalar<int>("SELECT @p0 + @id", new { id = 5 }), Throws.InstanceOf<DbException>());
    }
}
