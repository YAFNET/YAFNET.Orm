// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

namespace SlimRow.Tests;

/// <summary>
/// Commands that are cancelled or take too long while the server works on them.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class CommandTests(TestDriver driver) : DatabaseTest(driver)
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(8);

    private ServerDriver Server => (ServerDriver)this.Driver;

    [Test]
    public async Task A_Running_Command_Is_Cancelled()
    {
        await this.IsCancelled(token => this.Db.ExecuteAsync(this.Server.Sleep, token: token));
        await this.IsCancelled(token => this.Db.ScalarAsync<long>(this.Server.SlowQuery, token: token));
        await this.IsCancelled(token => this.Db.SelectAsync<long>(this.Server.SlowQuery, token: token));
    }

    [Test]
    public async Task A_Token_That_Is_Cancelled_Later_Has_No_Effect()
    {
        using var source = new CancellationTokenSource();
        Assert.That(await this.Db.ScalarAsync<int>("SELECT 1", token: source.Token), Is.EqualTo(1));
        source.Cancel();

        Assert.That(this.Db.Scalar<int>("SELECT 2"), Is.EqualTo(2));
    }

    [Test]
    public async Task Timeout_Of_An_Asynchronous_Command()
    {
        this.Db.OperationTimeout = 1;
        var watch = Stopwatch.StartNew();
        Assert.That(async () => await this.Db.ExecuteAsync(this.Server.Sleep), Throws.InstanceOf<DbException>().Or.TypeOf<TimeoutException>());
        Assert.That(async () => await this.Db.ScalarAsync<long>(this.Server.SlowQuery), Throws.InstanceOf<DbException>().Or.TypeOf<TimeoutException>());
        Assert.That(watch.Elapsed, Is.LessThan(Limit));

        // the connection can still be used
        Assert.That(await this.Db.ScalarAsync<int>("SELECT 1"), Is.EqualTo(1));
        Assert.That(this.Db.Scalar<int>("SELECT 2"), Is.EqualTo(2));
    }

    [Test]
    public void Timeout_Of_A_Synchronous_Command()
    {
        this.Db.OperationTimeout = 1;
        var watch = Stopwatch.StartNew();
        Assert.That(() => this.Db.Execute(this.Server.Sleep), Throws.InstanceOf<DbException>());
        Assert.That(watch.Elapsed, Is.LessThan(Limit));

        // the connection can still be used
        Assert.That(this.Db.Scalar<int>("SELECT 1"), Is.EqualTo(1));
    }

    /// <summary>
    /// The caller gets the task at once and not when the server has answered.
    /// </summary>
    [Test]
    public async Task An_Asynchronous_Command_Does_Not_Block_The_Caller()
    {
        await this.CancelLater(token =>
        {
            var watch = Stopwatch.StartNew();
            var task = this.Db.ExecuteAsync(this.Server.Sleep, token: token);
            Assert.That(task.IsCompleted, Is.False);
            Assert.That(watch.ElapsedMilliseconds, Is.LessThan(350));

            return task;
        });
    }

    /// <summary>
    /// The timeout of the command counts, also the one of a callback.
    /// </summary>
    [Test]
    public async Task The_Timeout_Of_The_Command_Is_Not_Changed()
    {
        var timeouts = new System.Collections.Generic.List<int>();
        this.Db.OperationTimeout = 44;
        this.Db.BeforeExecute = command => timeouts.Add(command.CommandTimeout);
        this.Db.AfterExecute = command => timeouts.Add(command.CommandTimeout);
        await this.Db.ScalarAsync<int>("SELECT 1");

        Assert.That(timeouts, Is.EqualTo(new[] { 44, 44 }));
    }

    /// <summary>
    /// A cancelled command takes nothing back but itself, except on PostgreSQL.
    /// </summary>
    [Test]
    public async Task Cancellation_In_A_Transaction()
    {
        using (var transaction = this.Db.BeginTransaction())
        {
            this.Db.Insert(new UserRole { UserID = 1, RoleID = 1 });
            await this.CancelLater(token => this.Db.ExecuteAsync(this.Server.Sleep, token: token));

            if (this.Driver.AbortsTransactions)
            {
                Assert.That(async () => await transaction.CommitAsync(), Throws.InstanceOf<DbException>());
            }
            else
            {
                await transaction.CommitAsync();
            }
        }

        Assert.That(this.Db.Count<UserRole>(), Is.EqualTo(this.Driver.AbortsTransactions ? 0 : 1));
    }

    [Test]
    public async Task Cancellation_Of_InsertAll_Takes_Back_Everything()
    {
        using var source = new CancellationTokenSource();
        var count = 0;
        this.Db.AfterExecute = _ =>
        {
            if (++count == 2)
            {
                source.Cancel();
            }
        };

        try
        {
            await this.Db.InsertAllAsync([NewUser("a"), NewUser("b"), NewUser("c")], source.Token);
            Assert.Fail("not cancelled");
        }
        catch (OperationCanceledException)
        {
            this.Db.AfterExecute = null;
        }

        Assert.That(this.Db.Count<User>(), Is.Zero);
        Assert.That(this.Db.CurrentTransaction, Is.Null);
    }

    private async Task IsCancelled(Func<CancellationToken, Task> run)
    {
        await this.CancelLater(run);

        // no order to stop is late and hits the next commands
        for (var i = 0; i < 5; i++)
        {
            Assert.That(await this.Db.ScalarAsync<int>("SELECT 1"), Is.EqualTo(1));
        }
    }

    private async Task CancelLater(Func<CancellationToken, Task> run)
    {
        using var source = new CancellationTokenSource(400);
        var watch = Stopwatch.StartNew();
        OperationCanceledException? cancelled = null;

        try
        {
            await run(source.Token);
        }
        catch (OperationCanceledException exception)
        {
            cancelled = exception;
        }

        Assert.That(cancelled, Is.Not.Null);
        Assert.That(watch.Elapsed, Is.LessThan(Limit));
    }
}
