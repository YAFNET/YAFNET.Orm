// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;

namespace YAF.Orm.Execution;

/// <summary>
/// Stops an asynchronous command that takes too long, for drivers that do not do this themselves.
/// </summary>
internal sealed class CommandWatch(DbCommand command)
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// The largest number of seconds a timer can have.
    /// </summary>
    private const int MaxTimeout = int.MaxValue / 1000;

    private readonly CancellationTokenSource finished = new();

    private Task? stopping;

    /// <summary>
    /// Runs the command with its own timeout.
    /// </summary>
    /// <exception cref="TimeoutException">The command needed more time than its timeout.</exception>
    public static async ValueTask<T> RunAsync<T>(DbCommand command, Func<DbCommand, ValueTask<T>> run)
    {
        var timeout = command.CommandTimeout;
        command.CommandTimeout = 0;

        try
        {
            return await new CommandWatch(command).RunAsync(run, timeout).ConfigureAwait(false);
        }
        finally
        {
            command.CommandTimeout = timeout;
        }
    }

    private async ValueTask<T> RunAsync<T>(Func<DbCommand, ValueTask<T>> run, int timeout)
    {
        using var limit = new CancellationTokenSource();

        if (timeout > 0)
        {
            limit.CancelAfter(TimeSpan.FromSeconds(Math.Min(timeout, MaxTimeout)));
        }

        // no token: StopAsync has to end normally, a cancelled task would throw in WasStoppedAsync
        var registration = limit.Token.Register(() => this.stopping = Task.Run(this.StopAsync, CancellationToken.None));
        Exception? error = null;

        try
        {
            var result = await run(command).ConfigureAwait(false);

            // it was too late to stop the command, or the server has no error for it
            if (!await this.WasStoppedAsync(registration).ConfigureAwait(false))
            {
                return result;
            }
        }
        catch (Exception exception)
        {
            if (!await this.WasStoppedAsync(registration).ConfigureAwait(false))
            {
                throw;
            }

            error = exception;
        }
        finally
        {
#pragma warning disable S6966 // the callback has ended already, and .NET Framework has no DisposeAsync here
            registration.Dispose();
#pragma warning restore S6966
            this.finished.Dispose();
        }

        throw new TimeoutException($"The command was stopped after its timeout of {timeout} seconds.", error);
    }

    /// <summary>
    /// Finds out if the command was stopped, and waits until no order to stop is on its way that would hit the next command.
    /// </summary>
    private async Task<bool> WasStoppedAsync(CancellationTokenRegistration registration)
    {
#pragma warning disable S6966 // .NET Framework has no asynchronous version of these methods, and both only take a moment
        // waits for a callback that is running, afterwards the task is known
        registration.Dispose();
        this.finished.Cancel();
#pragma warning restore S6966

        if (this.stopping == null)
        {
            return false;
        }

        await this.stopping.ConfigureAwait(false);

        return true;
    }

    /// <summary>
    /// Stops the command. The order has no effect if the server has not started the command yet, so it is repeated until the command has ended.
    /// </summary>
    private async Task StopAsync()
    {
        while (!this.finished.IsCancellationRequested)
        {
            try
            {
                command.Cancel();
            }
            catch (DbException)
            {
                // the driver needs a second connection for the order, the server may not have a free one at the moment
            }

            await Task.WhenAny(Task.Delay(RetryDelay, this.finished.Token)).ConfigureAwait(false);
        }
    }
}
