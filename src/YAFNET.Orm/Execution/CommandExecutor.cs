// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;

using YAF.Orm.Reading;

namespace YAF.Orm.Execution;

/// <summary>
/// Runs statements on a connection. The synchronous and the asynchronous methods of the library share this code: without asynchronous
/// steps every method is finished when it returns.
/// </summary>
internal sealed class CommandExecutor
{
    private readonly DatabaseConnection connection;

    private readonly bool isAsync;

    private readonly CancellationToken token;

    private CommandExecutor(IDbConnection connection, bool isAsync, CancellationToken token)
    {
        this.connection = GetConnection(connection);
        this.isAsync = isAsync;
        this.token = token;
    }

    public Dialect Dialect => this.connection.Dialect;

    /// <summary>
    /// Gets a value indicating whether the number of rows of an UPDATE is the number of rows it found.
    /// </summary>
    public bool ReportsFoundRows => this.Dialect.ReportsFoundRows(this.connection.InnerConnection);

    /// <summary>
    /// Gets a value indicating whether the connection has an open transaction.
    /// </summary>
    public bool HasTransaction => this.connection.CurrentTransaction != null;

    public static CommandExecutor Sync(IDbConnection connection)
    {
        return new CommandExecutor(connection, false, CancellationToken.None);
    }

    public static CommandExecutor Async(IDbConnection connection, CancellationToken token)
    {
        return new CommandExecutor(connection, true, token);
    }

    /// <summary>
    /// Gets an executor for the same connection that also runs after a cancellation. Steps that restore a state need it.
    /// </summary>
    public CommandExecutor WithoutCancellation()
    {
        return new CommandExecutor(this.connection, this.isAsync, CancellationToken.None);
    }

    public static DatabaseConnection GetConnection(IDbConnection connection)
    {
        return Guard.NotNull(connection, nameof(connection)) as DatabaseConnection
               ?? throw new InvalidOperationException(
                   $"The connection of the type {connection.GetType()} has no dialect. Use Database.Open for a new connection, or Database.Wrap for one that is open.");
    }

    /// <summary>
    /// Runs a statement and gets the number of rows.
    /// </summary>
    public ValueTask<int> ExecuteAsync(SqlStatement statement, Action<DbCommand>? prepare = null)
    {
        return this.RunAsync(statement, prepare, this.CountRowsAsync);
    }

    /// <summary>
    /// Runs an UPDATE and gets the number of its rows, without the ones that triggers have changed.
    /// </summary>
    public async ValueTask<int> UpdateAsync(SqlStatement update)
    {
        const string Name = "@updated_rows";

        if (this.Dialect.GetUpdatedRows(Name) is not { } query)
        {
            return await this.ExecuteAsync(update).ConfigureAwait(false);
        }

        DbParameter? rows = null;

        await this.ExecuteAsync(
            update,
            command =>
            {
                rows = command.CreateParameter();
                rows.ParameterName = Name;
                rows.DbType = DbType.Int32;
                rows.Direction = ParameterDirection.Output;
                command.Parameters.Add(rows);
                command.CommandText += "; " + query;
            }).ConfigureAwait(false);

        return (int)rows!.Value!;
    }

    /// <summary>
    /// Runs several statements and gets the number of rows. Statements with the same text share a command if possible.
    /// </summary>
    /// <param name="first">The first statement.</param>
    /// <param name="others">The other statements, it stands on the second one.</param>
    public async ValueTask<int> ExecuteAllAsync(SqlStatement first, IEnumerator<SqlStatement> others)
    {
        var count = 0;
        var command = this.connection.CreateCommand(first);

        try
        {
            count += await this.RunAsync(command, this.CountRowsAsync).ConfigureAwait(false);

            do
            {
                if (!this.connection.TryReuse(command, others.Current))
                {
                    await AsyncAdoNet.DisposeAsync(command, this.isAsync).ConfigureAwait(false);
                    command = this.connection.CreateCommand(others.Current);
                }

                count += await this.RunAsync(command, this.CountRowsAsync).ConfigureAwait(false);
            }
            while (others.MoveNext());

            return count;
        }
        finally
        {
            await AsyncAdoNet.DisposeAsync(command, this.isAsync).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Runs a bulk copy of the driver. The callbacks are not called: they get a command, and the driver does not run the one that is used here.
    /// </summary>
    /// <param name="text">The text for the activity.</param>
    /// <param name="rows">The rows.</param>
    /// <returns>The number of rows.</returns>
    public async ValueTask<int> BulkCopyAsync(string text, BulkCopyRows rows)
    {
        this.token.ThrowIfCancellationRequested();
        var command = this.connection.CreateCommand(new SqlStatement(text, []));

        try
        {
            using var activity = CommandActivity.Start(this.Dialect, command);

            try
            {
                await this.Dialect.BulkCopyAsync(command, rows, this.isAsync, this.token).ConfigureAwait(false);

                return rows.Count;
            }
            catch (Exception exception)
            {
                activity.SetError(exception);
                this.OnCommandError(exception);

                throw;
            }
        }
        finally
        {
            await AsyncAdoNet.DisposeAsync(command, this.isAsync).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Reads all rows.
    /// </summary>
    /// <typeparam name="T">The type of a row.</typeparam>
    /// <param name="statement">The statement.</param>
    /// <param name="shape">How the columns belong to the type.</param>
    /// <param name="isInternal">True if the library reads for itself, an unused column is not reported then.</param>
    /// <returns>The rows.</returns>
    public ValueTask<List<T>> ReadAsync<T>(SqlStatement statement, RowShape shape = RowShape.Row, bool isInternal = false)
    {
        return this.ReadAsync<T, List<T>>(
            statement,
            shape,
            isInternal,
            async (_, reader, row) =>
            {
                if (!this.isAsync)
                {
                    return ReadAll(reader, row);
                }

                var rows = new List<T>();

                while (await reader.ReadAsync(this.token).ConfigureAwait(false))
                {
                    rows.Add(row.Read(reader));
                }

                return rows;
            });
    }

    /// <summary>
    /// Reads the first row.
    /// </summary>
    public ValueTask<(bool IsFound, T? Value)> ReadFirstAsync<T>(SqlStatement statement, RowShape shape = RowShape.Row)
    {
        return this.ReadAsync<T, (bool, T?)>(
            statement,
            shape,
            false,
            async (_, reader, row) =>
            {
                var isFound = this.isAsync ? await reader.ReadAsync(this.token).ConfigureAwait(false) : reader.Read();

                return isFound ? (true, row.Read(reader)) : (false, default);
            });
    }

    /// <summary>
    /// Runs several statements in a transaction. If the connection has an open one, they belong to it.
    /// </summary>
    public async ValueTask<T> RunInTransactionAsync<T>(Func<ValueTask<T>> action)
    {
        if (this.connection.CurrentTransaction != null)
        {
            return await action().ConfigureAwait(false);
        }

        var transaction = await this.connection.BeginTransactionAsync(IsolationLevel.Unspecified, this.isAsync, this.token).ConfigureAwait(false);

        try
        {
            var result = await action().ConfigureAwait(false);
            await transaction.CommitAsync(this.isAsync, this.token).ConfigureAwait(false);

            return result;
        }
        finally
        {
            await transaction.DisposeAsync(this.isAsync).ConfigureAwait(false);
        }
    }

    private void OnCommandError(Exception exception)
    {
        if (this.connection.CurrentTransaction is DatabaseTransaction transaction)
        {
            transaction.OnCommandError(exception);
        }
    }

    private static List<T> ReadAll<T>(DbDataReader reader, RowReader<T> row)
    {
        var rows = new List<T>();

        while (reader.Read())
        {
            rows.Add(row.Read(reader));
        }

        return rows;
    }

    private ValueTask<TResult> ReadAsync<T, TResult>(
        SqlStatement statement,
        RowShape shape,
        bool isInternal,
        Func<DbCommand, DbDataReader, RowReader<T>, ValueTask<TResult>> read)
    {
        return this.connection.Source.OnUnusedColumn is { } report && !isInternal
            ? this.ReadAndReportAsync(statement, shape, read, report)
            : this.ReadAsync(statement, shape, read);
    }

    /// <summary>
    /// Reads and reports the unused columns afterwards. The command has ended then: an exception of the callback is no error of the command,
    /// and the callback can use the connection.
    /// </summary>
    private async ValueTask<TResult> ReadAndReportAsync<T, TResult>(
        SqlStatement statement,
        RowShape shape,
        Func<DbCommand, DbDataReader, RowReader<T>, ValueTask<TResult>> read,
        Action<UnusedColumn> report)
    {
        string[] names = [];
        var sql = statement.Text;

        var result = await this.ReadAsync<T, TResult>(
            statement,
            shape,
            (command, reader, row) =>
            {
                names = row.UnusedColumns;
                sql = command.CommandText;

                return read(command, reader, row);
            }).ConfigureAwait(false);

        foreach (var name in names)
        {
            report(new UnusedColumn(typeof(T), name, sql));
        }

        return result;
    }

    private ValueTask<TResult> ReadAsync<T, TResult>(
        SqlStatement statement,
        RowShape shape,
        Func<DbCommand, DbDataReader, RowReader<T>, ValueTask<TResult>> read)
    {
        return this.RunAsync(
            statement,
            null,
            async command =>
            {
                var reader = this.isAsync
                    ? await command.ExecuteReaderAsync(this.token).ConfigureAwait(false)
                    : command.ExecuteReader();

                try
                {
                    return await read(command, reader, this.Dialect.RowReaders.Get<T>(this.Dialect, reader, shape, statement.GetColumnNames(command.CommandText))).ConfigureAwait(false);
                }
                finally
                {
                    await AsyncAdoNet.DisposeAsync(reader, this.isAsync).ConfigureAwait(false);
                }
            });
    }

    private async ValueTask<int> CountRowsAsync(DbCommand command)
    {
        var count = this.isAsync
            ? await command.ExecuteNonQueryAsync(this.token).ConfigureAwait(false)
#pragma warning disable S6966 // the synchronous branch
            : command.ExecuteNonQuery();
#pragma warning restore S6966

        // the drivers have -1 for a statement that changes no rows
        return Math.Max(0, count);
    }

    private async ValueTask<T> RunAsync<T>(SqlStatement statement, Action<DbCommand>? prepare, Func<DbCommand, ValueTask<T>> run)
    {
        this.token.ThrowIfCancellationRequested();
        var command = this.connection.CreateCommand(statement);

        try
        {
            prepare?.Invoke(command);

            return await this.RunAsync(command, run).ConfigureAwait(false);
        }
        finally
        {
            await AsyncAdoNet.DisposeAsync(command, this.isAsync).ConfigureAwait(false);
        }
    }

    private async ValueTask<T> RunAsync<T>(DbCommand command, Func<DbCommand, ValueTask<T>> run)
    {
        this.token.ThrowIfCancellationRequested();
        this.connection.OnBeforeExecute(command);

        using var activity = CommandActivity.Start(this.Dialect, command);

        try
        {
            return this.isAsync
                ? await this.Dialect.RunAsync(command, run, this.token).ConfigureAwait(false)
                : await run(command).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            activity.SetError(exception);
            this.OnCommandError(exception);

            throw;
        }
        finally
        {
            this.connection.OnAfterExecute(command);
        }
    }
}
