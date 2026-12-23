// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

namespace SlimRow.Tests;

/// <summary>
/// Opening and wrapping connections, the options and the callbacks.
/// </summary>
[TestFixtureSource(typeof(Driver), nameof(Driver.Fixtures))]
public class ConnectionTests(Driver driver) : DatabaseTest(driver)
{
    [Test]
    public async Task Open_Creates_Connections_That_Are_Closed_By_Dispose()
    {
        var first = this.Database.Open();
        var second = await this.Database.OpenAsync();
        var inner = first.InnerConnection;
        var secondInner = second.InnerConnection;
        IDbConnection connection = second;

        Assert.Multiple(() =>
        {
            Assert.That(first.State, Is.EqualTo(ConnectionState.Open));
            Assert.That(inner, Is.Not.SameAs(secondInner));
            Assert.That(connection.GetDialect(), Is.SameAs(this.Database.Dialect));
            Assert.That(connection.From<User>().ToSql().Text, Does.EndWith("FROM \"yaf_User\""));
            Assert.That(first.ServerVersion, Is.EqualTo(inner.ServerVersion));
        });

        var closed = new List<object?>();
        inner.Disposed += (sender, _) => closed.Add(sender);
        secondInner.Disposed += (sender, _) => closed.Add(sender);
        first.Dispose();
        await second.DisposeAsync();

        Assert.Multiple(() =>
        {
            Assert.That(first.State, Is.EqualTo(ConnectionState.Closed));
            Assert.That(closed.Distinct(), Is.EqualTo(new[] { inner, secondInner }));
            Assert.That(() => first.Count<User>(), Throws.TypeOf<ObjectDisposedException>());
            Assert.That(() => first.Dispose(), Throws.Nothing);
        });
    }

    [Test]
    public void A_Failed_Open_Is_Reported()
    {
        var database = new Database(this.Database.Dialect, "Data Source=/no/such/folder/a.db;Mode=ReadOnly;Read Only=True;FailIfMissing=True");

        Assert.That(() => database.Open(), Throws.Exception);
        Assert.That(async () => await database.OpenAsync(), Throws.Exception);
    }

    [Test]
    public void Wrap_Does_Not_Close_The_Connection()
    {
        using var raw = this.OpenRaw();

        // the application lends the same connection to one command after the other
        for (var i = 1; i <= 3; i++)
        {
            using var db = this.Database.Wrap(raw);
            Assert.That(db.Insert(NewUser("u" + i), true), Is.EqualTo(i));
            Assert.That(db.InnerConnection, Is.SameAs(raw));
        }

        var wrapped = this.Database.Wrap(raw);
        wrapped.Close();
        Assert.That(raw.State, Is.EqualTo(ConnectionState.Open));
        using var again = this.Database.Wrap(wrapped);
        wrapped.Dispose();

        Assert.Multiple(() =>
        {
            Assert.That(again.Count<User>(), Is.EqualTo(3));
            Assert.That(raw.State, Is.EqualTo(ConnectionState.Open));
            Assert.That(() => wrapped.Count<User>(), Throws.TypeOf<ObjectDisposedException>());
        });
    }

    [Test]
    public void Wrap_Rejects_Connections_That_Can_Not_Work()
    {
        using var closed = this.Driver.CreateConnection(this.ConnectionString);
        using var other = new FakeConnection();

        Assert.Multiple(() =>
        {
            Assert.That(() => this.Database.Wrap(closed), Throws.InvalidOperationException.With.Message.Contains("Closed"));
            Assert.That(() => this.Database.Wrap(other), Throws.ArgumentException.With.Message.Contains("SQLite"));
            Assert.That(() => this.Database.Wrap(null!), Throws.ArgumentNullException);
        });
    }

    [Test]
    public void A_Connection_Without_Dialect_Is_A_Clear_Error()
    {
        using var raw = this.OpenRaw();

        Assert.Multiple(() =>
        {
            Assert.That(() => raw.Select<User>(), Throws.InvalidOperationException.With.Message.Contains("Database.Wrap"));
            Assert.That(async () => await raw.SelectAsync<User>(), Throws.InvalidOperationException.With.Message.Contains("Database.Wrap"));
            Assert.That(() => raw.From<User>(), Throws.InvalidOperationException);
            Assert.That(() => raw.Insert(NewUser("a")), Throws.InvalidOperationException);
        });
    }

    [Test]
    public void A_Dialect_Without_Driver_Can_Not_Open()
    {
        Assert.That(() => new Database(new FakeDialect(), "x").Open(), Throws.TypeOf<NotSupportedException>().With.Message.Contains("Wrap"));
    }

    /// <summary>
    /// The drivers turn foreign keys on, only the connection string changes this.
    /// </summary>
    [TestCase("")]
    [TestCase(";Foreign Keys=False")]
    [TestCase(";Foreign Keys=True")]
    public void The_Foreign_Key_Setting_Is_Not_Changed(string setting)
    {
        var text = "Data Source=:memory:" + setting;
        using var raw = this.Driver.CreateConnection(text);
        raw.Open();
        using var command = raw.CreateCommand();
        command.CommandText = "PRAGMA foreign_keys";
        var expected = Convert.ToInt32(command.ExecuteScalar());

        using var db = new Database(this.Database.Dialect, text).Open();
        using var wrapped = this.Database.Wrap(raw);

        Assert.Multiple(() =>
        {
            Assert.That(db.Scalar<int>("PRAGMA foreign_keys"), Is.EqualTo(expected));
            Assert.That(wrapped.Scalar<int>("PRAGMA foreign_keys"), Is.EqualTo(expected));
        });
    }

    [Test]
    public void Callbacks_Of_The_Database_And_Of_One_Connection()
    {
        var calls = new List<string>();
        var database = new Database(this.Database.Dialect, this.ConnectionString)
        {
            BeforeExecute = command => calls.Add("before " + command.CommandText),
            AfterExecute = command => calls.Add("after " + command.CommandText),
            CommandTimeout = 44
        };

        using var raw = this.OpenRaw();
        using var first = database.Wrap(raw);
        using var second = database.Wrap(raw);
        var own = new List<int>();
        first.BeforeExecute = command => own.Add(command.CommandTimeout);
        first.AfterExecute = _ => own.Add(-1);

        first.Execute("SELECT 1");
        second.Scalar<int>("SELECT 2");
        first.OperationTimeout = 55;
        Assert.That(() => first.Execute("SELECT wrong"), Throws.Exception);

        Assert.Multiple(() =>
        {
            Assert.That(own, Is.EqualTo(new[] { 44, -1, 55, -1 }));
            Assert.That(
                calls,
                Is.EqualTo(new[] { "before SELECT 1", "after SELECT 1", "before SELECT 2", "after SELECT 2", "before SELECT wrong", "after SELECT wrong" }));
        });
    }

    [Test]
    public void After_An_Error_Nothing_Stays_Open()
    {
        this.AddUsers();

        Assert.Multiple(() =>
        {
            Assert.That(() => this.Db.Select<User>("SELECT * FROM missing"), Throws.Exception);
            Assert.That(() => this.Db.Column<int>("SELECT Name FROM yaf_User"), Throws.TypeOf<InvalidCastException>().With.Message.Contains("'Name'"));
            Assert.That(async () => await this.Db.ColumnAsync<int>("SELECT Name FROM yaf_User"), Throws.TypeOf<InvalidCastException>());
            Assert.That(() => this.Db.Select<User>("DELETE FROM yaf_User WHERE 1 = 0"), Throws.InvalidOperationException.With.Message.Contains("Execute"));
        });

        // an open reader would lock the table
        Assert.That(() => this.Db.Execute("DROP TABLE yaf_User"), Throws.Nothing);
    }

    [Test]
    public async Task Cancellation()
    {
        this.AddUsers();
        using var source = new CancellationTokenSource();
        var token = source.Token;
        this.Db.AfterExecute = _ => source.Cancel();

        Assert.That(async () => await this.Db.InsertAllAsync([NewUser("a"), NewUser("b")], token), Throws.InstanceOf<OperationCanceledException>());
        this.Commands.Clear();

        Assert.That(async () => await this.Db.SelectAsync<User>(token: token), Throws.InstanceOf<OperationCanceledException>());
        Assert.That(async () => await this.Db.InsertAsync(NewUser("a"), token: token), Throws.InstanceOf<OperationCanceledException>());
        Assert.That(async () => await this.Db.BeginTransactionAsync(token), Throws.InstanceOf<OperationCanceledException>());
        Assert.That(async () => await this.Database.OpenAsync(token), Throws.InstanceOf<OperationCanceledException>());

        Assert.Multiple(() =>
        {
            Assert.That(this.Commands, Is.Empty);
            Assert.That(this.Db.CurrentTransaction, Is.Null);
            Assert.That(this.Db.Count<User>(), Is.EqualTo(40), "the first insert was taken back");
        });

        Assert.That(await this.Db.CountAsync<User>(), Is.EqualTo(40));
    }

    /// <summary>
    /// The compiled row readers and the models are shared by all connections.
    /// </summary>
    [Test]
    public void Parallel_Use_Of_The_Caches()
    {
        var users = this.AddUsers();
        var dialect = this.Driver.CreateDialect();
        var database = new Database(dialect, this.ConnectionString);

        Parallel.For(0, 200, new ParallelOptions { MaxDegreeOfParallelism = 16 }, i =>
        {
            using var db = database.Open();
            var user = users[i % 40];

            if (db.SingleById<User>(user.ID)!.Name != user.Name
                || db.Single<(string, int)>(db.From<User>().Where(x => x.ID == user.ID).Select(x => new { x.Name, x.ID })) != (user.Name, user.ID)
                || db.Select<ReadingTests.TopicRow>("SELECT UserID AS ID, Name AS UserName FROM yaf_User WHERE UserID = @id", new { id = user.ID }).Single().UserName != user.Name
                || db.Count<User>(x => x.ID <= user.ID) != user.ID)
            {
                throw new InvalidOperationException("Wrong row for " + user.Name);
            }
        });
    }

#if !NET481

    [Test]
    public void Activities()
    {
        var activities = new List<System.Diagnostics.Activity>();
        using var listener = new System.Diagnostics.ActivityListener
        {
            ShouldListenTo = source => source.Name == Database.ActivitySourceName,
            Sample = (ref System.Diagnostics.ActivityCreationOptions<System.Diagnostics.ActivityContext> _) => System.Diagnostics.ActivitySamplingResult.AllData,
            ActivityStopped = activities.Add
        };

        System.Diagnostics.ActivitySource.AddActivityListener(listener);
        this.Db.Execute("DELETE FROM yaf_User WHERE Name = @name", new { name = "secret" });
        Assert.That(() => this.Db.Execute("wrong"), Throws.Exception);

        Assert.Multiple(() =>
        {
            Assert.That(activities, Has.Count.EqualTo(2));
            Assert.That(activities[0].GetTagItem("db.system.name"), Is.EqualTo("sqlite"));
            Assert.That(activities[0].GetTagItem("db.query.text"), Is.EqualTo("DELETE FROM yaf_User WHERE Name = @p0"));
            Assert.That(activities[0].Kind, Is.EqualTo(System.Diagnostics.ActivityKind.Client));
            Assert.That(activities[1].Status, Is.EqualTo(System.Diagnostics.ActivityStatusCode.Error));
            Assert.That(activities[1].GetTagItem("error.type"), Is.Not.Null);
        });
    }

#endif
}
