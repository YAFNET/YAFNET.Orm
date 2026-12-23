// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

namespace SlimRow.Tests;

/// <summary>
/// The methods on a thread that has to run all continuations itself.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class SynchronizationContextTests(TestDriver driver) : DatabaseTest(driver)
{
    private ServerDriver Server => (ServerDriver)this.Driver;

    [Test]
    public void Synchronous_Methods_Do_Not_Wait_For_The_Context()
    {
        var posts = SingleThreadContext.Run(() =>
        {
            for (var i = 0; i < 3; i++)
            {
                using var db = this.Database.Open();
                db.DeleteAll<User>();
                var id = db.Insert(NewUser("a"), true);
                db.InsertAll([NewUser("b"), NewUser("c")]);
                db.BulkInsert(Enumerable.Range(0, 500).Select(x => NewUser("u" + x)));

                using (var transaction = db.BeginTransaction())
                {
                    db.UpdateOnly(() => new User { Name = "changed" }, x => x.ID == id);
                    transaction.Commit();
                }

                using (db.BeginTransaction())
                {
                    db.DeleteAll<User>();
                }

                Assert.That(db.SingleById<User>(id)!.Name, Is.EqualTo("changed"));
                Assert.That(db.Select<User>(), Has.Count.EqualTo(503));
                Assert.That(() => db.Execute("wrong"), Throws.InstanceOf<DbException>());
                db.OperationTimeout = 1;
                Assert.That(() => db.Execute(this.Server.Sleep), Throws.InstanceOf<DbException>());
            }

            return Task.CompletedTask;
        });

        Assert.That(posts, Is.Zero);
    }

    [Test]
    public void Asynchronous_Methods_Come_Back_To_The_Context()
    {
        var posts = SingleThreadContext.Run(async () =>
        {
            var thread = Environment.CurrentManagedThreadId;

            for (var i = 0; i < 3; i++)
            {
                await using var db = await this.Database.OpenAsync();
                await db.DeleteAllAsync<User>();
                var id = await db.InsertAsync(NewUser("a"), true);
                await db.InsertAllAsync([NewUser("b"), NewUser("c")]);
                await db.BulkInsertAsync(Enumerable.Range(0, 500).Select(x => NewUser("u" + x)));

                await using (var transaction = await db.BeginTransactionAsync())
                {
                    await db.UpdateOnlyAsync(() => new User { Name = "changed" }, x => x.ID == id);
                    await transaction.CommitAsync();
                }

                await using (await db.BeginTransactionAsync())
                {
                    await db.DeleteAllAsync<User>();
                }

                Assert.That((await db.SingleByIdAsync<User>(id))!.Name, Is.EqualTo("changed"));
                Assert.That(await db.SelectAsync<User>(), Has.Count.EqualTo(503));

                using var source = new CancellationTokenSource(200);
                await IsStopped<OperationCanceledException>(db.ExecuteAsync(this.Server.Sleep, token: source.Token));
                db.OperationTimeout = 1;
                await IsStopped<Exception>(db.ExecuteAsync(this.Server.Sleep));
                Assert.That(Environment.CurrentManagedThreadId, Is.EqualTo(thread));
            }
        });

        Assert.That(posts, Is.Positive);
    }

    private static async Task IsStopped<T>(Task task)
        where T : Exception
    {
        T? error = null;

        try
        {
            await task;
        }
        catch (T exception)
        {
            error = exception;
        }

        Assert.That(error, Is.Not.Null);
    }
}
