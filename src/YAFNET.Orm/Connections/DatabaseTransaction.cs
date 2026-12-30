// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace YAF.Orm;

/// <summary>
/// A transaction. All commands of its connection use it until it ends. If it is disposed without Commit, it is rolled back.
/// </summary>
public sealed class DatabaseTransaction : DbTransaction
#if NET481
    , IAsyncDisposable
#endif
{
    /// <summary>
    /// The open transactions by the connection of the driver, because an application can wrap the same connection several times.
    /// </summary>
    private static readonly ConditionalWeakTable<DbConnection, DatabaseTransaction> OpenTransactions = new();

    private readonly DatabaseConnection connection;

    private readonly DbConnection driverConnection;

    private bool isEnded;

    private bool isLost;

    private bool isDisposed;

    internal DatabaseTransaction(DatabaseConnection connection, DbTransaction inner)
    {
        this.connection = connection;
        this.driverConnection = connection.InnerConnection;
        this.InnerTransaction = inner;
        OpenTransactions.Add(this.driverConnection, this);
        this.driverConnection.StateChange += this.OnStateChange;
    }

    /// <summary>
    /// Gets the transaction of the driver, for features that only the driver has.
    /// </summary>
    public DbTransaction InnerTransaction { get; }

    /// <inheritdoc />
    public override IsolationLevel IsolationLevel => this.InnerTransaction.IsolationLevel;

    /// <summary>
    /// Gets or sets the error of the last command that failed, or null. The application decides if it commits the others nevertheless.
    /// </summary>
    internal Exception? CommandError { get; private set; }

    /// <summary>
    /// Gets the connection, or null after the end of the transaction.
    /// </summary>
    protected override DbConnection? DbConnection => this.isEnded ? null : this.connection;

    /// <summary>
    /// Saves the changes.
    /// </summary>
    public override void Commit()
    {
        this.CommitAsync(false, CancellationToken.None).GetResult();
    }

    /// <summary>
    /// Saves the changes.
    /// </summary>
    /// <param name="cancellationToken">The token that cancels the operation.</param>
    /// <returns>The end of the operation.</returns>
    public
#if !NET481
        override
#endif
        Task CommitAsync(CancellationToken cancellationToken = default)
    {
        return this.CommitAsync(true, cancellationToken).AsTask();
    }

    /// <summary>
    /// Takes back the changes.
    /// </summary>
    public override void Rollback()
    {
        this.RollbackAsync(false, CancellationToken.None).GetResult();
    }

    /// <summary>
    /// Takes back the changes.
    /// </summary>
    /// <param name="cancellationToken">The token that cancels the operation.</param>
    /// <returns>The end of the operation.</returns>
    public
#if !NET481
        override
#endif
        Task RollbackAsync(CancellationToken cancellationToken = default)
    {
        return this.RollbackAsync(true, cancellationToken).AsTask();
    }

    /// <summary>
    /// Takes back the changes if the transaction was not committed.
    /// </summary>
    /// <returns>The end of the operation.</returns>
    public
#if !NET481
        override
#endif
        async ValueTask DisposeAsync()
    {
        await this.DisposeAsync(true).ConfigureAwait(false);
        this.Dispose();
    }

    /// <summary>
    /// Finds the open transaction of a connection of the driver.
    /// </summary>
    internal static DatabaseTransaction? Find(DbConnection connection)
    {
        return OpenTransactions.TryGetValue(connection, out var transaction) ? transaction : null;
    }

    /// <summary>
    /// If the commit fails, the transaction is still open and is rolled back when it is disposed.
    /// </summary>
    internal async ValueTask CommitAsync(bool isAsync, CancellationToken token)
    {
        this.EnsureOpen();
        this.EnsureNotLost();

        if (this.CommandError != null && this.connection.Dialect.TransactionCheck is { } check)
        {
            using var command = this.driverConnection.CreateCommand();
            command.Transaction = this.InnerTransaction;
            command.CommandText = check;

            if (isAsync)
            {
                await command.ExecuteNonQueryAsync(token).ConfigureAwait(false);
            }
            else
            {
#pragma warning disable S6966 // the synchronous branch
                command.ExecuteNonQuery();
#pragma warning restore S6966
            }
        }

        await AsyncAdoNet.CommitAsync(this.InnerTransaction, isAsync, token).ConfigureAwait(false);
        this.End();
    }

    /// <summary>
    /// Keeps the error of a command, and if the server has ended the transaction because of it.
    /// </summary>
    internal void OnCommandError(Exception exception)
    {
        // the error that ended it explains more than the ones after it
        if (!this.isLost)
        {
            this.CommandError = exception;
            this.isLost = this.connection.Dialect.EndsTransaction(exception);
        }
    }

    /// <summary>
    /// Fails if the transaction is gone although nobody ended it here. SQL Server and MySQL roll it back after some errors, for example a
    /// deadlock, and the driver would run the next commands without a transaction.
    /// </summary>
    internal void EnsureNotLost()
    {
        // it is only asked while the transaction is open
        if (this.isLost || this.InnerTransaction.Connection == null)
        {
            throw new InvalidOperationException(
                "The transaction does not exist any more, the server can roll it back after an error. Dispose it and start a new one.",
                this.CommandError);
        }
    }

    internal async ValueTask DisposeAsync(bool isAsync)
    {
        if (this.isDisposed)
        {
            return;
        }

        this.isDisposed = true;
        this.End();
        await AsyncAdoNet.DisposeAsync(this.InnerTransaction, isAsync).ConfigureAwait(false);
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        // there is no finalizer, so it is always true
        this.DisposeAsync(false).GetResult();
        base.Dispose(disposing);
    }

    private async ValueTask RollbackAsync(bool isAsync, CancellationToken token)
    {
        this.EnsureOpen();
        await AsyncAdoNet.RollbackAsync(this.InnerTransaction, isAsync, token).ConfigureAwait(false);
        this.End();
    }

    private void EnsureOpen()
    {
        if (this.isEnded)
        {
            throw new InvalidOperationException("The transaction has ended already.");
        }
    }

    private void End()
    {
        if (!this.isEnded)
        {
            this.isEnded = true;
            OpenTransactions.Remove(this.driverConnection);
            this.driverConnection.StateChange -= this.OnStateChange;
        }
    }

    /// <summary>
    /// A closed connection has no transaction any more, also if it is opened again.
    /// </summary>
    private void OnStateChange(object sender, StateChangeEventArgs change)
    {
        if (change.CurrentState is ConnectionState.Closed or ConnectionState.Broken)
        {
            this.End();
        }
    }
}
