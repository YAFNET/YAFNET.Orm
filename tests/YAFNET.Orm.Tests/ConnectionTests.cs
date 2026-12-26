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

namespace YAF.Orm.Tests;

/// <summary>
/// Opening and wrapping connections, the options and the callbacks.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class ConnectionTests(TestDriver driver) : DatabaseTest(driver)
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
            Assert.That(connection.From<User>().ToSql().Text, Does.EndWith("FROM " + this.Database.Dialect.QuoteTable<User>()));
            Assert.That(first.ServerVersion, Is.EqualTo(inner.ServerVersion));
            Assert.That(first.ConnectionString, Is.EqualTo(inner.ConnectionString));
        });

        first.Dispose();
        await second.DisposeAsync();

        Assert.Multiple(() =>
        {
            Assert.That(first.State, Is.EqualTo(ConnectionState.Closed));
            Assert.That(IsClosed(inner) && IsClosed(secondInner), Is.True);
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
    public async Task AfterOpen_Is_Called_For_Each_Connection_The_Library_Opens()
    {
        var (change, read, value) = this.Driver.SessionSetting;
        var opened = new List<DatabaseConnection>();
        var commands = new List<string>();
        var database = new Database(this.Database.Dialect, this.ConnectionString)
        {
            AfterOpen = connection =>
            {
                Assert.That(connection.State, Is.EqualTo(ConnectionState.Open));
                opened.Add(connection);
                connection.Execute(change);
            },
            BeforeExecute = command => commands.Add(command.CommandText)
        };

        Assert.That(this.Db.Scalar<string>(read), Is.Not.EqualTo(value), "without the callback");

        using var first = database.Open();
        await using var second = await database.OpenAsync();
        Assert.That(opened, Is.EqualTo(new[] { first, second }));
        Assert.That(commands, Is.EqualTo(new[] { change, change }), "a command like every other one");
        Assert.That(first.Scalar<string>(read), Is.EqualTo(value));
        Assert.That(await second.ScalarAsync<string>(read), Is.EqualTo(value));

        using var raw = this.OpenRaw();
        using var wrapped = database.Wrap(raw);
        using var again = database.Wrap(first);
        Assert.That(opened, Has.Count.EqualTo(2), "not for a wrapped connection");
        Assert.That(wrapped.Scalar<string>(read), Is.Not.EqualTo(value));

        first.Close();
        first.Open();
        Assert.That(first.Scalar<string>(read), Is.EqualTo(value));
        first.Close();
        await first.OpenAsync();
        Assert.That(first.Scalar<string>(read), Is.EqualTo(value));
        Assert.That(opened, Is.EqualTo(new[] { first, second, first, first }), "opened again");

        // the application opens its own connection again
        raw.Close();
        wrapped.Open();
        raw.Close();
        await wrapped.OpenAsync();
        Assert.That(opened, Has.Count.EqualTo(4));
    }

    [Test]
    public async Task A_Connection_Is_Closed_If_AfterOpen_Throws()
    {
        var error = new TimeoutException("callback");
        var isBroken = true;
        DatabaseConnection? opened = null;
        var database = new Database(this.Database.Dialect, this.ConnectionString)
        {
            AfterOpen = connection =>
            {
                opened = connection;
                connection.Execute(this.Quote("DELETE FROM yaf_User"));

                if (isBroken)
                {
                    throw error;
                }
            }
        };

        Assert.That(() => database.Open(), Throws.Exception.SameAs(error));
        Assert.That(IsClosed(opened!), Is.True);
        opened = null;
        Assert.That(async () => await database.OpenAsync(), Throws.Exception.SameAs(error));
        Assert.That(IsClosed(opened!), Is.True);

        isBroken = false;
        using var db = database.Open();
        db.Close();
        isBroken = true;
        Assert.That(() => db.Open(), Throws.Exception.SameAs(error));
        Assert.That(db.State, Is.EqualTo(ConnectionState.Closed));
        Assert.That(async () => await db.OpenAsync(), Throws.Exception.SameAs(error));
        Assert.That(db.State, Is.EqualTo(ConnectionState.Closed));

        // a wrong statement is an error of the driver
        var wrong = new Database(this.Database.Dialect, this.ConnectionString) { AfterOpen = connection => connection.Execute("wrong") };
        Assert.That(() => wrong.Open(), Throws.InstanceOf<System.Data.Common.DbException>());
        Assert.That(async () => await wrong.OpenAsync(), Throws.InstanceOf<System.Data.Common.DbException>());

        isBroken = false;
        await db.OpenAsync();
        Assert.That(db.Count<User>(), Is.Zero);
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

    /// <summary>
    /// The connection can be used like the one of the driver.
    /// </summary>
    [Test]
    public void The_Members_Of_The_Driver()
    {
        using var raw = this.OpenRaw();
        using var db = this.Database.Wrap(raw);

        Assert.Multiple(() =>
        {
            Assert.That(db.DataSource, Is.EqualTo(raw.DataSource));
            Assert.That(db.ConnectionTimeout, Is.EqualTo(raw.ConnectionTimeout));
            Assert.That(db.ServerVersion, Is.EqualTo(raw.ServerVersion));
            Assert.That(db.GetSchema().Rows, Has.Count.EqualTo(raw.GetSchema().Rows.Count).And.Count.GreaterThan(0));
            Assert.That(db.GetSchema("MetaDataCollections").Rows, Has.Count.EqualTo(raw.GetSchema().Rows.Count));
            Assert.That(db.GetSchema("MetaDataCollections", []).Rows, Has.Count.EqualTo(raw.GetSchema().Rows.Count));
        });
    }

    [Test]
    public void The_Events_And_The_Connection_String_Of_The_Driver()
    {
        using var db = this.Database.Open();
        var states = new List<ConnectionState>();
        db.StateChange += OnChange;
        db.Close();
        db.ConnectionString = this.ConnectionString;
        db.Open();
        db.StateChange -= OnChange;
        db.Close();

        Assert.That(states, Is.EqualTo(new[] { ConnectionState.Closed, ConnectionState.Open }));

        void OnChange(object sender, StateChangeEventArgs e)
        {
            // only some drivers report this one
            if (e.CurrentState != ConnectionState.Connecting)
            {
                states.Add(e.CurrentState);
            }
        }
    }

    [Test]
    public void Wrap_Rejects_Connections_That_Can_Not_Work()
    {
        using var closed = this.Driver.CreateConnection(this.ConnectionString);
        using var other = new FakeConnection();

        Assert.Multiple(() =>
        {
            Assert.That(() => this.Database.Wrap(closed), Throws.InvalidOperationException.With.Message.Contains("Closed"));
            Assert.That(() => this.Database.Wrap(other), Throws.ArgumentException.With.Message.Contains(this.Db.Dialect.ServerName));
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
            Assert.That(() => this.Db.Column<int>(this.Quote("SELECT Name FROM yaf_User")), Throws.TypeOf<InvalidCastException>().With.Message.Contains("'Name'"));
            Assert.That(async () => await this.Db.ColumnAsync<int>(this.Quote("SELECT Name FROM yaf_User")), Throws.TypeOf<InvalidCastException>());
            Assert.That(() => this.Db.Select<User>(this.Quote("DELETE FROM yaf_User WHERE 1 = 0")), Throws.InvalidOperationException.With.Message.Contains("Execute"));
        });

        // an open reader would lock the table
        Assert.That(() => this.Db.Execute(this.Quote("DROP TABLE yaf_User")), Throws.Nothing);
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
                || db.Select<ReadingTests.TopicRow>(this.Quote("SELECT UserID AS ID, Name AS UserName FROM yaf_User WHERE UserID = @id"), new { id = user.ID }).Single().UserName != user.Name
                || db.Count<User>(x => x.ID <= user.ID) != user.ID)
            {
                throw new InvalidOperationException("Wrong row for " + user.Name);
            }
        });
    }

    /// <summary>
    /// Some drivers have no state any more after Dispose.
    /// </summary>
    private static bool IsClosed(IDbConnection connection)
    {
        try
        {
            return connection.State == ConnectionState.Closed;
        }
        catch (ObjectDisposedException)
        {
            return true;
        }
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
        this.Db.Execute(this.Quote("DELETE FROM yaf_User WHERE Name = @name"), new { name = "secret" });
        Assert.That(() => this.Db.Execute("wrong"), Throws.Exception);

        Assert.Multiple(() =>
        {
            Assert.That(activities, Has.Count.EqualTo(2));
            Assert.That(activities[0].GetTagItem("db.system.name"), Is.EqualTo(this.GetSystemName()));
            Assert.That(activities[0].GetTagItem("db.query.text"), Is.EqualTo(this.Quote("DELETE FROM yaf_User WHERE Name = @name")));
            Assert.That(activities[0].Kind, Is.EqualTo(System.Diagnostics.ActivityKind.Client));
            Assert.That(activities[1].Status, Is.EqualTo(System.Diagnostics.ActivityStatusCode.Error));
            Assert.That(activities[1].GetTagItem("error.type"), Is.Not.Null);
        });
    }

    private string GetSystemName()
    {
        return this.Db.Dialect.Kind switch
        {
            DatabaseKind.SqlServer => "microsoft.sql_server",
            DatabaseKind.MySql => "mysql",
            DatabaseKind.PostgreSql => "postgresql",
            _ => "sqlite"
        };
    }

#endif
}
