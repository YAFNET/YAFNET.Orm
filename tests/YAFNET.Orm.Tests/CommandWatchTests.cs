// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;
#if NET481
using System.Reflection;
using System.Threading;
#endif
using System.Threading.Tasks;

using NUnit.Framework;

namespace YAF.Orm.Tests;

/// <summary>
/// The timeout of asynchronous commands for drivers that have none. The tests need no database.
/// </summary>
[TestFixture]
public class CommandWatchTests
{
    private FakeConnection connection = null!;

    private DbCommand command = null!;

    [SetUp]
    public void Open()
    {
        this.connection = new FakeConnection();
        this.command = this.connection.CreateCommand();
        this.command.CommandTimeout = 1;
    }

    [TearDown]
    public void Close()
    {
        this.command.Dispose();
        this.connection.Dispose();
    }

    [TestCase(0)]
    [TestCase(30)]
    [TestCase(int.MaxValue)]
    public async Task A_Fast_Command_Is_Not_Stopped(int timeout)
    {
        this.command.CommandTimeout = timeout;
        var inside = -1;

        var result = await WatchedDialect.Run(this.command, async running =>
        {
            inside = running.CommandTimeout;
            await Task.Yield();

            return 5;
        });

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.EqualTo(5));
            Assert.That(inside, Is.Zero, "the driver must not have a timeout of its own");
            Assert.That(this.command.CommandTimeout, Is.EqualTo(timeout));
            Assert.That(this.connection.CancelCalls, Is.Zero);
        });
    }

    [Test]
    public void The_Error_Of_A_Command_Stays_The_Same()
    {
        var error = new InvalidOperationException("driver");

        Assert.That(async () => await WatchedDialect.Run<int>(this.command, _ => throw error), Throws.Exception.SameAs(error));
        Assert.That(this.command.CommandTimeout, Is.EqualTo(1));
        Assert.That(this.connection.CancelCalls, Is.Zero);
    }

    [Test]
    public void A_Slow_Command_Is_Stopped()
    {
        var error = new FakeException();
        var stopped = new TaskCompletionSource<int>();
        this.connection.Cancelling = () => stopped.TrySetException(error);

        Assert.That(
            async () => await WatchedDialect.Run(this.command, _ => new ValueTask<int>(stopped.Task)),
            Throws.TypeOf<TimeoutException>().With.Message.Contains("1 seconds").And.InnerException.SameAs(error));
        Assert.That(this.command.CommandTimeout, Is.EqualTo(1));
    }

    /// <summary>
    /// The order to stop can fail, and it can come before the server has started the command.
    /// </summary>
    [Test]
    public void The_Order_To_Stop_Is_Repeated()
    {
        var stopped = new TaskCompletionSource<int>();
        this.connection.Cancelling = () =>
        {
            if (this.connection.CancelCalls == 1)
            {
                throw new FakeException();
            }

            if (this.connection.CancelCalls == 3)
            {
                stopped.TrySetResult(5);
            }
        };

        // the command ends without an error, but too late
        Assert.That(
            async () => await WatchedDialect.Run(this.command, _ => new ValueTask<int>(stopped.Task)),
            Throws.TypeOf<TimeoutException>().With.InnerException.Null);
        Assert.That(this.connection.CancelCalls, Is.GreaterThanOrEqualTo(3));
    }

#if NET481

    /// <summary>
    /// The driver of PostgreSQL has no timeout for asynchronous commands on .NET Framework. The method is protected.
    /// </summary>
    [Test]
    public async Task PostgreSql_Is_Watched()
    {
        var method = typeof(PostgreSQL.PostgreSqlDialect).GetMethod("RunAsync", BindingFlags.Instance | BindingFlags.NonPublic)!.MakeGenericMethod(typeof(int));
        Func<DbCommand, ValueTask<int>> run = running => new ValueTask<int>(running.CommandTimeout);

        var inside = await (ValueTask<int>)method.Invoke(Check.PostgreSql, [this.command, run, CancellationToken.None])!;

        Assert.That(inside, Is.Zero, "the driver must not have a timeout of its own");
        Assert.That(this.command.CommandTimeout, Is.EqualTo(1));
    }

#endif

    private sealed class WatchedDialect : FakeDialect
    {
        public static ValueTask<T> Run<T>(DbCommand command, Func<DbCommand, ValueTask<T>> run)
        {
            return RunWatchedAsync(command, run);
        }
    }

    private sealed class FakeException() : DbException("driver");
}
