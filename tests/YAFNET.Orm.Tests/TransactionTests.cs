// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

namespace YAF.Orm.Tests;

/// <summary>
/// Transactions.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class TransactionTests(TestDriver driver) : DatabaseTest(driver)
{
    [Test]
    public async Task Commit_Keeps_And_Dispose_Takes_Back()
    {
        using (var transaction = this.Db.BeginTransaction())
        {
            this.Db.Insert(NewUser("a"));
            await this.Db.InsertAsync(NewUser("b"));
            Assert.That(this.Db.CurrentTransaction, Is.SameAs(transaction));
            transaction.Commit();
        }

        await using (var transaction = await this.Db.BeginTransactionAsync())
        {
            await this.Db.InsertAsync(NewUser("c"));
            await transaction.CommitAsync();
        }

        using (this.Db.BeginTransaction())
        {
            this.Db.DeleteAll<User>();
            Assert.That(this.Db.Count<User>(), Is.Zero);
        }

        await using (await this.Db.BeginTransactionAsync(IsolationLevel.Serializable))
        {
            await this.Db.DeleteAllAsync<User>();
        }

        using (var transaction = this.Db.BeginTransaction())
        {
            this.Db.DeleteAll<User>();
            transaction.Rollback();
            Assert.That(this.Db.CurrentTransaction, Is.Null);
        }

        await using (var transaction = await this.Db.BeginTransactionAsync())
        {
            await this.Db.DeleteAllAsync<User>();
            await transaction.RollbackAsync();
        }

        Assert.That(this.Db.Column<string>(this.Quote("SELECT Name FROM yaf_User ORDER BY Name")), Is.EqualTo(new[] { "a", "b", "c" }));
    }

    [Test]
    public async Task A_Cancelled_Token_Does_Not_End_The_Transaction()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();

        using (var transaction = this.Db.BeginTransaction())
        {
            this.Db.Insert(NewUser("a"));

            Assert.That(async () => await transaction.CommitAsync(source.Token), Throws.InstanceOf<OperationCanceledException>());
            Assert.That(async () => await transaction.RollbackAsync(source.Token), Throws.InstanceOf<OperationCanceledException>());
            Assert.That(this.Db.CurrentTransaction, Is.SameAs(transaction));
            await transaction.CommitAsync();
        }

        Assert.That(this.Db.Count<User>(), Is.EqualTo(1));
    }

    [Test]
    public void A_Failed_Command_Leaves_The_Transaction_To_The_Application()
    {
        using (var transaction = this.Db.BeginTransaction())
        {
            this.Db.Insert(new UserRole { UserID = 1, RoleID = 1 });
            Assert.That(() => this.Db.Insert(new UserRole { UserID = 1, RoleID = 1 }), Throws.Exception);

            if (this.Driver.AbortsTransactions)
            {
                Assert.That(() => this.Db.Insert(new UserRole { UserID = 1, RoleID = 2 }), Throws.Exception);
                Assert.That(() => transaction.Commit(), Throws.Exception, "nothing would be stored");
            }
            else
            {
                this.Db.Insert(new UserRole { UserID = 1, RoleID = 2 });
                transaction.Commit();
            }
        }

        Assert.That(this.Db.Count<UserRole>(), Is.EqualTo(this.Driver.AbortsTransactions ? 0 : 2));
    }

    [Test]
    public void An_Exception_Takes_Back_Everything()
    {
        void Run()
        {
            using var transaction = this.Db.BeginTransaction();
            this.Db.Insert(new UserRole { UserID = 1, RoleID = 1 });
            this.Db.InsertAll([new UserRole { UserID = 2, RoleID = 1 }, new UserRole { UserID = 1, RoleID = 1 }]);
            transaction.Commit();
        }

        Assert.That(Run, Throws.Exception);
        Assert.That(this.Db.Count<UserRole>(), Is.Zero);
        Assert.That(this.Db.CurrentTransaction, Is.Null);
    }

    [Test]
    public void A_Second_Transaction_Is_Rejected_And_The_First_Goes_On()
    {
        using (var transaction = this.Db.BeginTransaction())
        {
            Assert.That(() => this.Db.BeginTransaction(), Throws.InvalidOperationException.With.Message.Contains("already"));
            Assert.That(async () => await this.Db.BeginTransactionAsync(), Throws.InvalidOperationException);

            // these use the open one
            this.Db.InsertAll([NewUser("a"), NewUser("b")]);
            this.Db.BulkInsert(this.CreateUsers());
            Assert.That(this.Db.CurrentTransaction, Is.SameAs(transaction));
        }

        Assert.That(this.Db.Count<User>(), Is.Zero);
    }

    [Test]
    public void An_Ended_Transaction_Can_Not_Be_Used()
    {
        var transaction = this.Db.BeginTransaction();
        Assert.That(transaction.Connection, Is.SameAs(this.Db));
        transaction.Commit();

        Assert.Multiple(() =>
        {
            Assert.That(transaction.Connection, Is.Null);
            Assert.That(() => transaction.Commit(), Throws.InvalidOperationException);
            Assert.That(() => transaction.Rollback(), Throws.InvalidOperationException);
            Assert.That(() => transaction.Dispose(), Throws.Nothing);
            Assert.That(() => transaction.Dispose(), Throws.Nothing);
        });
    }

    [Test]
    public void Other_Interfaces_Start_The_Same_Transaction()
    {
        using (var transaction = ((IDbConnection)this.Db).BeginTransaction())
        {
            using var command = ((IDbConnection)this.Db).CreateCommand();
            command.CommandText = this.Quote("INSERT INTO UserRole VALUES (1, 1)");
            command.ExecuteNonQuery();
            Assert.That(this.Db.Count<UserRole>(), Is.EqualTo(1));
            Assert.That(transaction, Is.InstanceOf<DatabaseTransaction>());
        }

        Assert.That(this.Db.Count<UserRole>(), Is.Zero);
    }

    /// <summary>
    /// An application that wraps its connection again for each command still uses the transaction.
    /// </summary>
    [Test]
    public void The_Transaction_Belongs_To_The_Lent_Connection()
    {
        using var raw = this.OpenRaw();
        DatabaseTransaction transaction;

        using (var first = this.Database.Wrap(raw))
        {
            transaction = first.BeginTransaction();
            first.Insert(NewUser("a"));
        }

        using (var second = this.Database.Wrap(raw))
        {
            Assert.That(second.CurrentTransaction, Is.SameAs(transaction));
            second.InsertAll([NewUser("b"), NewUser("c")]);
            Assert.That(() => second.BeginTransaction(), Throws.InvalidOperationException);
        }

        transaction.Rollback();

        using var third = this.Database.Wrap(raw);
        Assert.That(third.Count<User>(), Is.Zero);
        Assert.That(third.CurrentTransaction, Is.Null);
    }

    [Test]
    public void A_Transaction_Of_The_Driver_Can_Be_Used()
    {
        using var raw = this.OpenRaw();
        using var transaction = raw.BeginTransaction();
        using var db = this.Database.Wrap(raw, transaction);
        db.InsertAll([NewUser("a"), NewUser("b")]);
        Assert.That(() => db.BeginTransaction(), Throws.InvalidOperationException);
        transaction.Rollback();

        using var again = this.Database.Wrap(raw);
        Assert.That(again.CurrentTransaction, Is.Null);
        Assert.That(again.Count<User>(), Is.Zero);
        again.BeginTransaction().Commit();
    }

    /// <summary>
    /// The driver ends its transaction if the connection is closed, so the new session has none.
    /// </summary>
    [Test]
    public void A_Lent_Connection_That_Is_Opened_Again_Has_No_Transaction()
    {
        using var raw = this.OpenRaw();
        using var db = this.Database.Wrap(raw);
        using var lost = db.BeginTransaction();
        db.Insert(NewUser("lost"));
        raw.Close();
        raw.Open();

        Assert.That(db.CurrentTransaction, Is.Null);
        Assert.That(() => lost.Commit(), Throws.InvalidOperationException);

        using (var transaction = db.BeginTransaction())
        {
            db.Insert(NewUser("a"));
            transaction.Commit();
        }

        Assert.That(this.Db.Select<User>().Select(user => user.Name), Is.EqualTo(new[] { "a" }));
    }

    /// <summary>
    /// With a savepoint the transaction can go on after an error, also in PostgreSQL.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task Commit_After_An_Error_And_A_Savepoint(bool isAsync)
    {
        var isSqlServer = this.Db.Dialect.Kind == DatabaseKind.SqlServer;

        using (var transaction = this.Db.BeginTransaction())
        {
            this.Db.Insert(NewUser("a"));
            this.Db.Execute(isSqlServer ? "SAVE TRANSACTION s" : "SAVEPOINT s");
            Assert.That(() => this.Db.Execute("SELECT * FROM missing"), Throws.Exception);
            this.Db.Execute(isSqlServer ? "ROLLBACK TRANSACTION s" : "ROLLBACK TO SAVEPOINT s");

            if (isAsync)
            {
                await transaction.CommitAsync();
            }
            else
            {
                transaction.Commit();
            }
        }

        Assert.That(this.Db.Count<User>(), Is.EqualTo(1));
    }

    [Test]
    public async Task Transactions_By_The_Interfaces()
    {
        IDbConnection db = this.Db;

        using (var transaction = await db.BeginTransactionAsync())
        {
            Assert.That(transaction, Is.SameAs(this.Db.CurrentTransaction));
            Assert.That(transaction.IsolationLevel, Is.EqualTo(transaction.InnerTransaction.IsolationLevel));
        }

#if !NET481
        await using (var transaction = await ((System.Data.Common.DbConnection)this.Db).BeginTransactionAsync())
        {
            Assert.That(transaction, Is.SameAs(this.Db.CurrentTransaction));
        }

#endif
        Assert.That(this.Db.CurrentTransaction, Is.Null);
    }

    [Test]
    public void Wrap_With_A_Transaction_Of_The_Library_Or_A_Strange_One()
    {
        using var raw = this.OpenRaw();
        using var first = this.Database.Wrap(raw);

        using (var transaction = first.BeginTransaction())
        {
            using var second = this.Database.Wrap(raw, transaction);
            second.Insert(NewUser("a"));
            transaction.Rollback();
        }

        Assert.That(first.Count<User>(), Is.Zero);
        Assert.That(() => this.Database.Wrap(raw, new StrangeTransaction()), Throws.ArgumentException.With.Message.Contains(nameof(StrangeTransaction)));
    }

    [Test]
    public void Closing_The_Connection_Takes_Back_The_Transaction()
    {
        var db = this.Database.Open();
        var transaction = db.BeginTransaction();
        db.Insert(NewUser("a"));
        db.Dispose();

        Assert.That(this.Db.Count<User>(), Is.Zero);
        Assert.That(() => transaction.Commit(), Throws.InvalidOperationException);
        Assert.That(() => transaction.Dispose(), Throws.Nothing);

        using var again = this.Database.Open();
        again.BeginTransaction();
        again.Insert(NewUser("a"));
        again.Close();
        again.Open();
        Assert.That(again.Count<User>(), Is.Zero);
        Assert.That(again.CurrentTransaction, Is.Null);
    }

    [Test]
    public async Task Statements_In_A_Transaction_Of_InsertAll()
    {
        await this.Db.InsertAllAsync(Enumerable.Range(1, 3).Select(i => NewUser("u" + i)));

        Assert.That(this.Commands, Has.Count.EqualTo(3));
        Assert.That(this.Commands, Has.All.StartsWith("INSERT"));
    }

    private sealed class StrangeTransaction : IDbTransaction
    {
        public IDbConnection? Connection => null;

        public IsolationLevel IsolationLevel => IsolationLevel.Unspecified;

        public void Commit()
        {
        }

        public void Rollback()
        {
        }

        public void Dispose()
        {
        }
    }
}