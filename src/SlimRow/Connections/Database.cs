// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;

namespace SlimRow;

/// <summary>
/// A database: its dialect, the connection string and the options. It can't be changed and can be used by several threads, an application
/// creates it once.
/// </summary>
/// <param name="dialect">The dialect.</param>
/// <param name="connectionString">The connection string. The library does not change it. It is not used by <see cref="Wrap"/>.</param>
public sealed class Database(Dialect dialect, string connectionString)
{
    /// <summary>
    /// Gets the name of the ActivitySource with an activity for each command. There are no activities on .NET Framework.
    /// </summary>
    public static string ActivitySourceName { get; } = typeof(Database).Assembly.GetName().Name!;

    /// <summary>
    /// Gets the dialect.
    /// </summary>
    public Dialect Dialect { get; } = Guard.NotNull(dialect, nameof(dialect));

    /// <summary>
    /// Gets the connection string.
    /// </summary>
    public string ConnectionString { get; } = Guard.NotNull(connectionString, nameof(connectionString));

    /// <summary>
    /// Gets the number of seconds a command can run, 0 for no limit, or null for the default of the driver.
    /// </summary>
    public int? CommandTimeout { get; init; }

    /// <summary>
    /// Gets the action that is called before each command of the library. Several threads can call it at the same time.
    /// </summary>
    public Action<DbCommand>? BeforeExecute { get; init; }

    /// <summary>
    /// Gets the action that is called after each command of the library, also after one that failed. The rows of a SELECT are read at this
    /// time. Several threads can call it at the same time.
    /// </summary>
    public Action<DbCommand>? AfterExecute { get; init; }

    /// <summary>
    /// Gets the action that is called with each connection directly after it was opened, for example to run a PRAGMA that the connection
    /// string does not know. The connections of a migrator are opened in the same way. It is not called for <see cref="Wrap"/>.
    /// </summary>
    /// <remarks>
    /// Its commands run before the connection is given to the caller, in <see cref="OpenAsync(CancellationToken)"/> too. If the action throws, the
    /// connection is closed and the caller gets the exception. It is also called if the driver takes the connection from its pool. Several
    /// threads can call it at the same time.
    /// </remarks>
    public Action<DatabaseConnection>? AfterOpen { get; init; }

    /// <summary>
    /// Opens a new connection.
    /// </summary>
    /// <returns>The connection. The caller has to dispose it.</returns>
    public DatabaseConnection Open()
    {
        return this.OpenAsync(false, CancellationToken.None).GetResult();
    }

    /// <summary>
    /// Opens a new connection.
    /// </summary>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The connection. The caller has to dispose it.</returns>
    public Task<DatabaseConnection> OpenAsync(CancellationToken token = default)
    {
        return this.OpenAsync(true, token).AsTask();
    }

    /// <summary>
    /// Uses a connection that is already open. To dispose the result does not close the connection and does not end a transaction, so an
    /// application can wrap the same connection again for each command.
    /// </summary>
    /// <param name="connection">The open connection of the driver.</param>
    /// <param name="transaction">
    /// The transaction of the connection if it was started with the driver. A transaction that was started with
    /// <see cref="DatabaseConnection.BeginTransaction()"/> is known, also if the connection is wrapped again. Not every driver tells when
    /// its transaction has ended, so the connection has to be wrapped again afterwards.
    /// </param>
    /// <returns>The connection with the dialect.</returns>
    public DatabaseConnection Wrap(IDbConnection connection, IDbTransaction? transaction = null)
    {
        Guard.NotNull(connection, nameof(connection));

        if (connection is DatabaseConnection wrapped)
        {
            transaction ??= wrapped.CurrentTransaction;
            connection = wrapped.InnerConnection;
        }

        if (connection is not DbConnection inner || !this.Dialect.IsSupported(inner))
        {
            throw new ArgumentException($"A connection of the type {connection.GetType()} can't be used with the dialect for {this.Dialect.ServerName}.", nameof(connection));
        }

        if ((inner.State & ConnectionState.Open) == 0)
        {
            throw new InvalidOperationException($"The connection is not open, its state is {inner.State}.");
        }

        return new DatabaseConnection(this, inner, false, transaction switch
        {
            null => null,
            DatabaseTransaction known => known.InnerTransaction,
            DbTransaction other => other,
            _ => throw new ArgumentException($"A transaction of the type {transaction.GetType()} can't be used.", nameof(transaction))
        });
    }

    private async ValueTask<DatabaseConnection> OpenAsync(bool isAsync, CancellationToken token)
    {
        // not every driver looks at the token if it has a connection in its pool
        token.ThrowIfCancellationRequested();

        var connection = this.Dialect.CreateConnection(this.ConnectionString);

        try
        {
            if (isAsync)
            {
                await connection.OpenAsync(token).ConfigureAwait(false);
            }
            else
            {
                connection.Open();
            }

            var result = new DatabaseConnection(this, connection, true, null);
            this.AfterOpen?.Invoke(result);

            return result;
        }
        catch
        {
            await AsyncAdoNet.DisposeAsync(connection, isAsync).ConfigureAwait(false);

            throw;
        }
    }
}
