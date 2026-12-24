// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

namespace YAF.Orm.Tests;

/// <summary>
/// Runs the continuations of a method on one thread, like ASP.NET on .NET Framework or a window. A method that blocks this thread until a
/// continuation has run never comes back.
/// </summary>
internal sealed class SingleThreadContext : SynchronizationContext
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    private readonly BlockingCollection<(SendOrPostCallback Callback, object? State)> work = [];

    private int posts;

    /// <summary>
    /// Runs a method on a new thread.
    /// </summary>
    /// <returns>The number of continuations that came back to the thread.</returns>
    public static int Run(Func<Task> action)
    {
        var context = new SingleThreadContext();
        ExceptionDispatchInfo? error = null;

        var thread = new Thread(() =>
        {
            try
            {
                context.RunAll(action);
            }
            catch (Exception exception)
            {
                error = ExceptionDispatchInfo.Capture(exception);
            }
        })
        {
            IsBackground = true
        };

        thread.Start();
        Assert.That(thread.Join(Limit), Is.True, "the thread is blocked");
        error?.Throw();

        return context.posts;
    }

    public override void Post(SendOrPostCallback d, object? state)
    {
        Interlocked.Increment(ref this.posts);
        this.work.Add((d, state));
    }

    public override void Send(SendOrPostCallback d, object? state)
    {
        throw new NotSupportedException();
    }

    private void RunAll(Func<Task> action)
    {
        SetSynchronizationContext(this);
        var task = action();
        task.ContinueWith(_ => this.work.CompleteAdding(), TaskScheduler.Default);

        foreach (var (callback, state) in this.work.GetConsumingEnumerable())
        {
            callback(state);
        }

        task.GetAwaiter().GetResult();
    }
}
