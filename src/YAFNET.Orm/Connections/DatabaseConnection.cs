// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;

namespace YAF.Orm;

/// <summary>
/// An open connection with a dialect. The operations are extension methods of IDbConnection, see <see cref="ConnectionExtensions"/>. Like
/// every connection it must not be used by several threads at the same time.
/// </summary>
public sealed class DatabaseConnection : DbConnection
#if NET481
    , IAsyncDisposable
#endif
{
    private readonly DbConnection inner;

    private readonly bool isOwned;

    private readonly DbTransaction? driverTransaction;

    private bool isDisposed;

    internal DatabaseConnection(Database database, DbConnection inner, bool isOwned, DbTransaction? driverTransaction)
    {
        this.Source = database;
        this.inner = inner;
        this.isOwned = isOwned;
        this.driverTransaction = driverTransaction;
        this.OperationTimeout = database.CommandTimeout;
    }

    /// <inheritdoc />
    public override event StateChangeEventHandler? StateChange
    {
        add => this.InnerConnection.StateChange += value;
        remove => this.inner.StateChange -= value;
    }

    /// <summary>
    /// Gets the database this connection was opened or wrapped with.
    /// </summary>
    public Database Source { get; }

    /// <summary>
    /// Gets the dialect.
    /// </summary>
    public Dialect Dialect => this.Source.Dialect;

    /// <summary>
    /// Gets the connection of the driver, for features that only the driver has.
    /// </summary>
    public DbConnection InnerConnection => this.isDisposed ? throw new ObjectDisposedException(nameof(DatabaseConnection)) : this.inner;

    /// <summary>
    /// Gets or sets the number of seconds a command of this connection can run, 0 for no limit, or null for the default of the driver.
    /// It starts with the value of the database.
    /// </summary>
    public int? OperationTimeout { get; set; }

    /// <summary>
    /// Gets or sets the action that is called before each command of this connection, after the one of the database.
    /// </summary>
    public Action<DbCommand>? BeforeExecute { get; set; }

    /// <summary>
    /// Gets or sets the action that is called after each command of this connection, after the one of the database.
    /// </summary>
    public Action<DbCommand>? AfterExecute { get; set; }

    /// <summary>
    /// Gets the open transaction that the commands use, or null.
    /// </summary>
    public DbTransaction? CurrentTransaction =>
        DatabaseTransaction.Find(this.InnerConnection)
        ?? (this.driverTransaction is { Connection: not null } ? this.driverTransaction : null);

    /// <inheritdoc />
    [AllowNull]
    public override string ConnectionString
    {
        get => this.inner.ConnectionString;
        set => this.InnerConnection.ConnectionString = value;
    }

    /// <inheritdoc />
    public override string Database => this.inner.Database;

    /// <inheritdoc />
    public override string DataSource => this.inner.DataSource;

    /// <inheritdoc />
    public override string ServerVersion => this.InnerConnection.ServerVersion;

    /// <inheritdoc />
    public override int ConnectionTimeout => this.inner.ConnectionTimeout;

    /// <inheritdoc />
    public override ConnectionState State => this.isDisposed ? ConnectionState.Closed : this.inner.State;

    /// <summary>
    /// Starts a transaction. All commands of the connection use it, also if the connection is wrapped again. If it is disposed without
    /// Commit, it is rolled back.
    /// </summary>
    /// <returns>The transaction.</returns>
    /// <exception cref="InvalidOperationException">The connection has an open transaction.</exception>
    public new DatabaseTransaction BeginTransaction()
    {
        return this.BeginTransaction(IsolationLevel.Unspecified);
    }

    /// <summary>
    /// Starts a transaction. All commands of the connection use it, also if the connection is wrapped again. If it is disposed without
    /// Commit, it is rolled back.
    /// </summary>
    /// <param name="isolationLevel">The isolation level.</param>
    /// <returns>The transaction.</returns>
    /// <exception cref="InvalidOperationException">The connection has an open transaction.</exception>
    public new DatabaseTransaction BeginTransaction(IsolationLevel isolationLevel)
    {
        return this.BeginTransactionAsync(isolationLevel, false, CancellationToken.None).GetResult();
    }

    /// <summary>
    /// Starts a transaction. All commands of the connection use it, also if the connection is wrapped again. If it is disposed without
    /// Commit, it is rolled back.
    /// </summary>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The transaction.</returns>
    /// <exception cref="InvalidOperationException">The connection has an open transaction.</exception>
    public
#if !NET481
        new
#endif
        ValueTask<DatabaseTransaction> BeginTransactionAsync(CancellationToken token = default)
    {
        return this.BeginTransactionAsync(IsolationLevel.Unspecified, true, token);
    }

    /// <summary>
    /// Starts a transaction. All commands of the connection use it, also if the connection is wrapped again. If it is disposed without
    /// Commit, it is rolled back.
    /// </summary>
    /// <param name="isolationLevel">The isolation level.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The transaction.</returns>
    /// <exception cref="InvalidOperationException">The connection has an open transaction.</exception>
    public
#if !NET481
        new
#endif
        ValueTask<DatabaseTransaction> BeginTransactionAsync(IsolationLevel isolationLevel, CancellationToken token = default)
    {
        return this.BeginTransactionAsync(isolationLevel, true, token);
    }

    /// <inheritdoc />
    public override void ChangeDatabase(string databaseName)
    {
        this.InnerConnection.ChangeDatabase(databaseName);
    }

    /// <summary>
    /// Opens the connection again after <see cref="Close"/>. <see cref="YAF.Orm.Database.AfterOpen"/> is called, but not for a connection that was
    /// only wrapped.
    /// </summary>
    public override void Open()
    {
        var needsCall = this.NeedsAfterOpen();
        this.InnerConnection.Open();

        if (needsCall)
        {
            this.OnAfterOpen();
        }
    }

    /// <summary>
    /// Opens the connection again after <see cref="Close"/>. <see cref="YAF.Orm.Database.AfterOpen"/> is called, but not for a connection that was
    /// only wrapped.
    /// </summary>
    /// <param name="cancellationToken">The token that cancels the operation.</param>
    /// <returns>The end of the operation.</returns>
    public override async Task OpenAsync(CancellationToken cancellationToken)
    {
        var needsCall = this.NeedsAfterOpen();
        await this.InnerConnection.OpenAsync(cancellationToken).ConfigureAwait(false);

        if (needsCall)
        {
            this.OnAfterOpen();
        }
    }

    /// <summary>
    /// Closes the connection and rolls back an open transaction. A connection that was only wrapped stays open, it belongs to the
    /// application.
    /// </summary>
    public override void Close()
    {
        if (this.isOwned && !this.isDisposed)
        {
            try
            {
                DatabaseTransaction.Find(this.inner)?.Dispose();
            }
            finally
            {
                // the driver can throw if the server has ended the connection
                this.inner.Close();
            }
        }
    }

    /// <inheritdoc />
    public override DataTable GetSchema()
    {
        return this.InnerConnection.GetSchema();
    }

    /// <inheritdoc />
    public override DataTable GetSchema(string collectionName)
    {
        return this.InnerConnection.GetSchema(collectionName);
    }

    /// <inheritdoc />
    public override DataTable GetSchema(string collectionName, string?[] restrictionValues)
    {
        return this.InnerConnection.GetSchema(collectionName, restrictionValues);
    }

    /// <summary>
    /// Closes the connection if it was opened by the library.
    /// </summary>
    /// <returns>The end of the operation.</returns>
    public
#if !NET481
        override
#endif
        async ValueTask DisposeAsync()
    {
        await this.ReleaseAsync(true).ConfigureAwait(false);
        this.Dispose();
    }

    /// <summary>
    /// Creates a command with the parameters, the transaction and the timeout.
    /// </summary>
    internal DbCommand CreateCommand(SqlStatement statement)
    {
        var command = this.CreateDbCommand();

        try
        {
            command.CommandText = statement.Text;

            this.AddParameters(command, statement);

            return command;
        }
        catch
        {
            command.Dispose();

            throw;
        }
    }

    /// <summary>
    /// Uses a command again for a statement with the same text. The driver can keep what it knows about the text. It is not done with
    /// callbacks: they can change a command or keep it.
    /// </summary>
    /// <returns>False if the statement needs a new command.</returns>
    internal bool TryReuse(DbCommand command, SqlStatement statement)
    {
        if (command.CommandText != statement.Text
            || this.BeforeExecute != null || this.AfterExecute != null || this.Source.BeforeExecute != null || this.Source.AfterExecute != null)
        {
            return false;
        }

        command.Parameters.Clear();
        this.AddParameters(command, statement);

        return true;
    }

    internal void OnBeforeExecute(DbCommand command)
    {
        this.Source.BeforeExecute?.Invoke(command);
        this.BeforeExecute?.Invoke(command);
    }

    internal void OnAfterExecute(DbCommand command)
    {
        this.Source.AfterExecute?.Invoke(command);
        this.AfterExecute?.Invoke(command);
    }

    internal async ValueTask<DatabaseTransaction> BeginTransactionAsync(IsolationLevel isolationLevel, bool isAsync, CancellationToken token)
    {
        if (this.CurrentTransaction != null)
        {
            throw new InvalidOperationException("The connection has an open transaction already. A transaction inside of another one is not supported.");
        }

        // not every driver looks at the token
        token.ThrowIfCancellationRequested();

        var transaction = await AsyncAdoNet.BeginAsync(this.InnerConnection, isolationLevel, isAsync, token).ConfigureAwait(false);

        return new DatabaseTransaction(this, transaction);
    }

    /// <inheritdoc />
    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
    {
        return this.BeginTransaction(isolationLevel);
    }

#if !NET481

    /// <inheritdoc />
    protected override async ValueTask<DbTransaction> BeginDbTransactionAsync(IsolationLevel isolationLevel, CancellationToken cancellationToken)
    {
        return await this.BeginTransactionAsync(isolationLevel, true, cancellationToken).ConfigureAwait(false);
    }

#endif

    /// <summary>
    /// Creates a command of the driver that uses the open transaction.
    /// </summary>
    /// <returns>The command.</returns>
    /// <exception cref="InvalidOperationException">The server has rolled back the open transaction.</exception>
    protected override DbCommand CreateDbCommand()
    {
        var transaction = this.CurrentTransaction;
        (transaction as DatabaseTransaction)?.EnsureNotLost();
        var command = this.InnerConnection.CreateCommand();

        if (transaction != null)
        {
            command.Transaction = transaction is DatabaseTransaction known ? known.InnerTransaction : transaction;
        }

        if (this.OperationTimeout != null)
        {
            command.CommandTimeout = this.OperationTimeout.Value;
        }

        return command;
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            this.ReleaseAsync(false).GetResult();
        }

        base.Dispose(disposing);
    }

    /// <summary>
    /// Some drivers ignore Open for a connection that is open already.
    /// </summary>
    private bool NeedsAfterOpen()
    {
        return this.isOwned && this.Source.AfterOpen != null && (this.InnerConnection.State & ConnectionState.Open) == 0;
    }

    private void OnAfterOpen()
    {
        try
        {
            this.Source.AfterOpen!(this);
        }
        catch
        {
            this.Close();

            throw;
        }
    }

    private void AddParameters(DbCommand command, SqlStatement statement)
    {
        foreach (var value in statement.Parameters)
        {
            var parameter = command.CreateParameter();
            this.Dialect.SetParameter(parameter, value);
            command.Parameters.Add(parameter);
        }
    }

    private async ValueTask ReleaseAsync(bool isAsync)
    {
        if (this.isDisposed)
        {
            return;
        }

        this.isDisposed = true;

        if (!this.isOwned)
        {
            return;
        }

        try
        {
            if (DatabaseTransaction.Find(this.inner) is { } transaction)
            {
                await transaction.DisposeAsync(isAsync).ConfigureAwait(false);
            }
        }
        finally
        {
            await AsyncAdoNet.DisposeAsync(this.inner, isAsync).ConfigureAwait(false);
        }
    }
}
