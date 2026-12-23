// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using SlimRow.Execution;
using SlimRow.Text;

namespace SlimRow.Schemas;

/// <summary>
/// The connection for a change that needs several steps. The steps are asynchronous if the application called an asynchronous method.
/// </summary>
public sealed class SchemaSession
{
    private readonly CommandExecutor executor;

    internal SchemaSession(CommandExecutor executor)
    {
        this.executor = executor;
    }

    /// <summary>
    /// Gets a value indicating whether the connection has an open transaction.
    /// </summary>
    public bool HasTransaction => this.executor.HasTransaction;

    /// <summary>
    /// Runs a statement.
    /// </summary>
    /// <param name="sql">The statement.</param>
    /// <returns>The end of the operation.</returns>
    public async ValueTask ExecuteAsync(SqlFragment sql)
    {
        await this.executor.ExecuteAsync(SqlWriter.ToStatement(this.executor.Dialect, sql)).ConfigureAwait(false);
    }

    /// <summary>
    /// Runs a statement that restores a state, also if the operation was cancelled.
    /// </summary>
    /// <param name="sql">The statement.</param>
    /// <returns>The end of the operation.</returns>
    public async ValueTask RestoreAsync(SqlFragment sql)
    {
        await this.executor.WithoutCancellation().ExecuteAsync(SqlWriter.ToStatement(this.executor.Dialect, sql)).ConfigureAwait(false);
    }

    /// <summary>
    /// Runs a query.
    /// </summary>
    /// <typeparam name="T">The type of a row.</typeparam>
    /// <param name="sql">The query.</param>
    /// <returns>The rows.</returns>
    public ValueTask<List<T>> ReadAsync<T>(SqlFragment sql)
    {
        return this.executor.ReadAsync<T>(SqlWriter.ToStatement(this.executor.Dialect, sql), isInternal: true);
    }

    /// <summary>
    /// Runs several steps in a transaction. An open one is used.
    /// </summary>
    /// <param name="action">The steps.</param>
    /// <returns>The end of the operation.</returns>
    public async ValueTask RunInTransactionAsync(Func<ValueTask> action)
    {
        await this.executor.RunInTransactionAsync(async () =>
        {
            await action().ConfigureAwait(false);

            return true;
        }).ConfigureAwait(false);
    }
}
