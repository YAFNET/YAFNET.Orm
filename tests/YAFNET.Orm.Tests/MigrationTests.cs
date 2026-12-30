// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

using YAF.Orm.Migrations;

namespace YAF.Orm.Tests;

/// <summary>
/// Each migration runs once.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class MigrationTests(TestDriver driver) : SchemaTest(driver)
{
    /// <summary>
    /// What a migration does if it is run; the tests change it.
    /// </summary>
    private static Action<DatabaseConnection>? step;

    [SetUp]
    public void Reset()
    {
        step = null;
    }

    [Test]
    public void Migrations_Run_Once_In_Their_Order()
    {
        var migrator = new Migrator(this.Database, typeof(Migration2), typeof(Migration1));
        var start = DateTime.UtcNow.AddSeconds(-2);

        var result = migrator.Run();
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Completed, Is.EqualTo(new[] { "Migration2", "Migration1" }));
        Assert.That(result.Skipped, Is.Empty);
        Assert.That(this.Db.ColumnExists<Owner>(x => x.Name), Is.True);

        result = migrator.Run(true);
        Assert.That(result.Completed, Is.Empty);
        Assert.That(result.Skipped, Is.EqualTo(new[] { "Migration2", "Migration1" }));

        var rows = this.Db.Select<MigrationRecord>().OrderBy(row => row.Id).ToList();
        Assert.That(rows.Select(row => (row.Name, row.Description)), Is.EqualTo(new[] { ("Migration2", "Creates the table: it's new"), ("Migration1", "Migration1") }));
        Assert.That(rows, Has.All.Matches<MigrationRecord>(row =>
            row!.CreatedDate >= start && row.CompletedDate >= start && row.CompletedDate <= DateTime.UtcNow.AddSeconds(2)
            && row.ConnectionString == null && row.ErrorCode == null && row.ErrorMessage == null && row.ErrorStackTrace == null));
        Assert.That(rows[0].Log, Does.Contain("CREATE TABLE").And.Contain("yaf_Owner").And.EndsWith("finished"));
    }

    [Test]
    public void The_Table_Can_Be_Created_Alone()
    {
        var migrator = new Migrator(this.Database);

        Assert.That(migrator.InitializeTable(), Is.True);
        Assert.That(migrator.InitializeTable(), Is.False);
        Assert.That(this.Diff(typeof(MigrationRecord)), Is.Empty);
        Assert.That(migrator.Run().IsSuccess, Is.True);
    }

    /// <summary>
    /// An emoji has two characters in .NET, one of them alone can't be stored.
    /// </summary>
    [Test]
    public void The_Message_Of_An_Error_Is_Not_Cut_In_An_Emoji()
    {
        var length = this.Select(4000, 255, 5000, 5000);
        step = _ => throw new InvalidOperationException(new string('x', length - 1) + "\U0001F600");
        this.Db.CreateTable<Owner>();

        Assert.That(new Migrator(this.Database, typeof(FailingMigration)).Run().IsSuccess, Is.False);
        Assert.That(
            this.Db.Select<MigrationRecord>().Single().ErrorMessage,
            Is.EqualTo(new string('x', length - 1) + (this.Kind is DatabaseKind.SqlServer or DatabaseKind.MySql ? string.Empty : "\U0001F600")));
    }

    [Test]
    public void A_Failed_Migration_Is_Saved_And_Run_Again()
    {
        var message = new string('x', 5000);
        step = db =>
        {
            db.Insert(new Owner { Name = "lost" });

            throw new InvalidOperationException(message);
        };
        this.Db.CreateTable<Owner>();
        var migrator = new Migrator(this.Database, typeof(FailingMigration), typeof(Migration1));

        var result = migrator.Run();
        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.Error!.Migration, Is.EqualTo("FailingMigration"));
        Assert.That(result.Error.InnerException, Is.TypeOf<InvalidOperationException>());
        Assert.That(result.Completed, Is.Empty);
        Assert.That(this.Db.Count<Owner>(), Is.Zero);

        var row = this.Db.Select<MigrationRecord>().Single();
        Assert.That((row.Name, row.CompletedDate, row.ErrorCode), Is.EqualTo(("FailingMigration", (DateTime?)null, "InvalidOperationException")));
        Assert.That(row.ErrorMessage, Is.EqualTo(message.Substring(0, this.Select(4000, 255, 5000, 5000))));
        Assert.That(row.ErrorStackTrace, Does.Contain(message).And.Contain(nameof(this.A_Failed_Migration_Is_Saved_And_Run_Again)));
        Assert.That(row.Log, Does.Contain("INSERT INTO"));

        // an error of the database
        step = db => db.Execute("SELECT * FROM nothing");
        var exception = Assert.Throws<MigrationException>(() => migrator.Run(true));
        Assert.That(exception!.Message, Does.StartWith("The migration FailingMigration failed: "));
        Assert.That(this.Db.Select<MigrationRecord>().Single().Log, Does.Contain("SELECT * FROM nothing"));

        step = db => db.Insert(new Owner { Name = "a" });
        Assert.That(migrator.Run().Completed, Is.EqualTo(new[] { "FailingMigration", "Migration1" }));
        Assert.That(this.Db.Count<Owner>(), Is.EqualTo(1));

        var done = this.Db.Single<MigrationRecord>(x => x.Id == row.Id);
        Assert.That(done!.CompletedDate, Is.Not.Null);
        Assert.That((done.CreatedDate, done.ErrorCode, done.ErrorMessage, done.ErrorStackTrace), Is.EqualTo((row.CreatedDate, (string?)null, (string?)null, (string?)null)));
        Assert.That(this.Db.Count<MigrationRecord>(), Is.EqualTo(2));
    }

    [Test]
    public void A_Changed_Table_Is_Rolled_Back()
    {
        this.Db.CreateTable<Owner>();
        step = db =>
        {
            db.CreateTable<Item>();

            throw new InvalidOperationException("error");
        };

        Assert.That(new Migrator(this.Database, typeof(FailingMigration)).Run().IsSuccess, Is.False);

        // MySQL has committed at the CREATE TABLE
        Assert.That(this.Db.TableExists<Item>(), Is.EqualTo(this.Kind == DatabaseKind.MySql));
    }

    /// <summary>
    /// The rows of the application that were written before by another library.
    /// </summary>
    [Test]
    public void Rows_Of_Another_Program()
    {
        new Migrator(this.Database).InitializeTable();
        var completed = this.Select("'2025-02-03T04:05:06.123'", "'2025-02-03 04:05:06'", "'2025-02-03 04:05:06.123456'", "'2025-02-03 04:05:06.1234567Z'");
        this.Run(
            "INSERT INTO [yaf_Migration] ([Name], [Description], [CreatedDate], [CompletedDate], [ConnectionString], [Log]) "
            + $"VALUES ('Migration2', 'old', {completed}, {completed}, 'Server=x', 'log')");
        this.Run(
            "INSERT INTO [yaf_Migration] ([Name], [Description], [CreatedDate], [CompletedDate], [ConnectionString], [NamedConnection], [ErrorCode], [ErrorMessage], [Meta]) "
            + $"VALUES ('Migration1', 'old', {completed}, NULL, 'Server=x', 'named', 'SomeError', 'text', 'meta')");

        var result = new Migrator(this.Database, typeof(Migration2), typeof(Migration1)).Run(true);
        Assert.That(result.Skipped, Is.EqualTo(new[] { "Migration2" }));
        Assert.That(result.Completed, Is.EqualTo(new[] { "Migration1" }));

        var rows = this.Db.Select<MigrationRecord>().OrderBy(row => row.Id).ToList();
        Assert.That(rows, Has.Count.EqualTo(2));
        Assert.That(rows[0].Description, Is.EqualTo("old"));
        Assert.That(rows[0].CompletedDate, Is.EqualTo(this.Driver.Round(new DateTime(2025, 2, 3, 4, 5, 6, DateTimeKind.Utc))).Within(TimeSpan.FromSeconds(1)));
        Assert.That((rows[1].Meta, rows[1].NamedConnection, rows[1].ErrorCode, rows[1].Description), Is.EqualTo(("meta", "named", (string?)null, "Migration1")));
    }

    [Test]
    public void A_Migration_Is_Taken_Back()
    {
        var migrator = new Migrator(this.Database, typeof(Migration2), typeof(Migration1));
        Assert.That(migrator.Revert<Migration2>(), Is.False);
        migrator.Run(true);

        Assert.That(migrator.Revert<Migration2>(), Is.True);
        Assert.That(this.Db.TableExists<Owner>(), Is.False);
        Assert.That(this.Db.Select<MigrationRecord>().Single().Name, Is.EqualTo("Migration1"));

        var exception = Assert.Throws<MigrationException>(() => migrator.Revert<Migration1>());
        Assert.That(exception!.InnerException, Is.TypeOf<NotSupportedException>());
        Assert.That(this.Db.Count<MigrationRecord>(), Is.EqualTo(1));
        Assert.That(migrator.Run().Completed, Is.EqualTo(new[] { "Migration2" }));
    }

    [Test]
    public void A_Migration_Without_A_Transaction()
    {
        new Migrator(this.Database, typeof(MigrationWithoutTransaction)).Run(true);

        Assert.That(this.Db.Count<Owner>(), Is.EqualTo(1));
        Assert.That(this.Db.Exists<MigrationRecord>(x => x.Name == "MigrationWithoutTransaction" && x.CompletedDate != null), Is.True);
    }

    /// <summary>
    /// On SQLite PRAGMA synchronous has to be set before the transaction of the migration starts.
    /// </summary>
    [Test]
    public void AfterOpen_Is_Called_For_The_Connections_Of_The_Migrator()
    {
        var (change, read, value) = this.Driver.SessionSetting;
        var opened = 0;
        string? found = null;
        var database = new Database(this.Database.Dialect, this.ConnectionString)
        {
            AfterOpen = db =>
            {
                opened++;
                db.Execute(change);
            }
        };
        step = db => found = db.Scalar<string>(read);
        var migrator = new Migrator(database, typeof(FailingMigration), typeof(Migration2));

        migrator.InitializeTable();
        Assert.That(opened, Is.EqualTo(1));
        migrator.Run(true);
        Assert.That((opened, found), Is.EqualTo((2, value)));
        Assert.That(this.Db.Single<MigrationRecord>(x => x.Name == "FailingMigration")!.Log, Does.Contain(read).And.Not.Contain(change), "it does not belong to the migration");
        migrator.Revert<Migration2>();
        Assert.That(opened, Is.EqualTo(3));

        var failing = new Database(this.Database.Dialect, this.ConnectionString) { AfterOpen = _ => throw new TimeoutException() };
        Assert.That(() => new Migrator(failing, typeof(Migration2)).Run(), Throws.TypeOf<TimeoutException>());
        Assert.That(this.Db.Exists<MigrationRecord>(x => x.Name == "Migration2"), Is.False);
    }

    /// <summary>
    /// The library reads the catalog and its own table without a report, the reads of a migration belong to the application.
    /// </summary>
    [Test]
    public async Task Unused_Columns_Of_The_Library_Are_Not_Reported()
    {
        var found = new List<string>();
        var database = new Database(this.Database.Dialect, this.ConnectionString) { OnUnusedColumn = column => found.Add(column.Name) };
        var migrator = new Migrator(database, typeof(Migration2), typeof(FailingMigration));
        step = _ => throw new TimeoutException();
        migrator.InitializeTable();
        this.Run("ALTER TABLE [yaf_Migration] ADD [Extra] INT NULL");
        Assert.That(migrator.Run().IsSuccess, Is.False);

        step = db => db.Select<Owner>("SELECT 1 AS id, 2 AS extra");
        Assert.That(migrator.Run(true).Completed, Is.EqualTo(new[] { "FailingMigration" }));
        Assert.That(found, Is.EqualTo(new[] { "extra" }));
        found.Clear();
        Assert.That(migrator.Revert<Migration2>(), Is.True);

        using var db = database.Open();
        db.CreateTable<Owner>();
        db.CreateTable<Item>();
        Assert.That(db.GetSchemaDiff([typeof(Owner), typeof(Item), typeof(MigrationRecord)]), Has.Count.EqualTo(1));
        Assert.That(await db.GetSchemaDiffAsync<Item>(), Is.Empty);
        db.GetColumns<Item>();
        db.GetIndexes<Item>();
        db.GetTableNames();

        if (this.Kind == DatabaseKind.Sqlite)
        {
            db.RebuildTable<Item>();
        }

        Assert.That(found, Is.Empty);
    }

    /// <summary>
    /// PostgreSQL accepts no command after an error, also not the one that saves the migration. The row with the error is saved nevertheless.
    /// </summary>
    [Test]
    public void A_Migration_That_Ignores_An_Error()
    {
        step = db => Assert.That(() => db.Execute("SELECT * FROM missing"), Throws.InstanceOf<System.Data.Common.DbException>());

        var result = new Migrator(this.Database, typeof(FailingMigration)).Run();
        var row = this.Db.Select<MigrationRecord>().Single();

        Assert.That(result.IsSuccess, Is.EqualTo(!this.Driver.AbortsTransactions));
        Assert.That(row.CompletedDate == null, Is.EqualTo(this.Driver.AbortsTransactions));
        Assert.That(row.ErrorMessage == null, Is.EqualTo(!this.Driver.AbortsTransactions));
    }

    /// <summary>
    /// Neither of the two errors is lost.
    /// </summary>
    [Test]
    public void The_Error_Of_A_Migration_Can_Not_Be_Saved()
    {
        step = db =>
        {
            db.DropTable<MigrationRecord>();

            throw new InvalidOperationException("step");
        };

        var error = new Migrator(this.Database, typeof(FailingMigrationWithoutTransaction)).Run().Error!;
        var errors = ((AggregateException)error.InnerException!).InnerExceptions;

        Assert.That(error.Migration, Is.EqualTo(nameof(FailingMigrationWithoutTransaction)));
        Assert.That(errors, Has.Count.EqualTo(2));
        Assert.That(errors[0].Message, Is.EqualTo("step"));
        Assert.That(errors[1], Is.InstanceOf<System.Data.Common.DbException>());
    }

    [Test]
    public void The_Classes_Are_Checked()
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => new Migrator(this.Database, typeof(Owner)), Throws.ArgumentException.With.Message.Contains("is no migration"));
            Assert.That(() => new Migrator(this.Database, typeof(MigrationBase)), Throws.ArgumentException);
            Assert.That(() => new Migrator(this.Database, typeof(WithParameter)), Throws.ArgumentException.With.Message.Contains("constructor"));
            Assert.That(() => new Migrator(this.Database, typeof(Migration1), typeof(Migration1)), Throws.ArgumentException.With.Message.Contains("several migrations"));
            Assert.That(() => new Migration1().Db, Throws.InvalidOperationException);
        });

        var result = new Migrator(this.Database, typeof(FailingConstructor)).Run();
        Assert.That(result.Error!.InnerException!.Message, Is.EqualTo("constructor"));
        Assert.That(this.Db.Select<MigrationRecord>().Single().ErrorMessage, Is.EqualTo("constructor"));
    }

    [YAF.Orm.Attributes.Description("Creates the table: it's new")]
    private class Migration2 : MigrationBase
    {
        public override void Up()
        {
            Assert.That(this.Transaction, Is.Not.Null);
            this.Db.CreateTable<Owner>();
            this.Log.Append("finished");
        }

        public override void Down()
        {
            this.Db.DropTable<Owner>();
        }
    }

    private class Migration1 : MigrationBase
    {
        public override void Up()
        {
        }
    }

    private class FailingMigration : MigrationBase
    {
        public override void Up()
        {
            step!(this.Db);
        }
    }

    private class MigrationWithoutTransaction : MigrationBase
    {
        protected override bool UsesTransaction => false;

        public override void Up()
        {
            Assert.That(this.Transaction, Is.Null);
            Assert.That(this.Db.CurrentTransaction, Is.Null);
            this.Db.CreateTable<Owner>();
            this.Db.Insert(new Owner { Name = "a" });

            if (this.Db.Dialect.Kind == DatabaseKind.Sqlite)
            {
                this.Db.RebuildTable<Owner>();
            }
        }
    }

    private class FailingMigrationWithoutTransaction : FailingMigration
    {
        protected override bool UsesTransaction => false;
    }

    private class WithParameter(int number) : MigrationBase
    {
        public override void Up()
        {
            this.Log.Append(number);
        }
    }

    private class FailingConstructor : MigrationBase
    {
        public FailingConstructor()
        {
            throw new InvalidOperationException("constructor");
        }

        public override void Up()
        {
        }
    }

    /// <summary>
    /// What the application has set on the connection is there again after each migration, and also while it runs.
    /// </summary>
    [Test]
    public void The_Settings_Of_The_Connection_Stay()
    {
        var commands = new List<string>();
        var database = new Database(this.Driver.CreateDialect(), this.ConnectionString)
        {
            CommandTimeout = 77,
            AfterOpen = db => db.BeforeExecute = command => commands.Add(command.CommandText)
        };

        Assert.That(new Migrator(database, typeof(FirstWithTimeout), typeof(SecondWithTimeout)).Run().IsSuccess, Is.True);
        Assert.That(commands, Has.Some.Contains("SELECT 101").And.Some.Contains("SELECT 102"));
        Assert.That(this.Db.Select<MigrationRecord>().Single(row => row.Name == nameof(SecondWithTimeout)).Log, Does.Contain("SELECT 102").And.EndsWith("77"));
    }

    private class FirstWithTimeout : MigrationBase
    {
        public override void Up()
        {
            this.Db.OperationTimeout = 5;
            this.Db.BeforeExecute = null;
            this.Db.Execute("SELECT 100");
            this.Db.BeforeExecute = null;
            this.Db.OperationTimeout = 5;
        }
    }

    private class SecondWithTimeout : MigrationBase
    {
        public override void Up()
        {
            this.Db.Execute("SELECT 101");
            this.Db.Execute("SELECT 102");
            this.Log.Append(this.Db.OperationTimeout);
        }
    }
}
