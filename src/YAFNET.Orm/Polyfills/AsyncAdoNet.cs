// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Data;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;

namespace YAF.Orm;

/// <summary>
/// The steps of ADO.NET that are synchronous or asynchronous depending on the caller. .NET Framework has no asynchronous version of some
/// of them, they run synchronously there.
/// </summary>
internal static class AsyncAdoNet
{
#pragma warning disable S5034 // the operation is finished already

    /// <summary>
    /// Gets the result of an operation that was started without asynchronous steps, so it is finished already.
    /// </summary>
    public static T GetResult<T>(this ValueTask<T> task)
    {
        return task.GetAwaiter().GetResult();
    }

    /// <summary>
    /// Ends an operation that was started without asynchronous steps, so it is finished already.
    /// </summary>
    public static void GetResult(this ValueTask task)
    {
        task.GetAwaiter().GetResult();
    }

#pragma warning restore S5034

#if NET481

    public static ValueTask<DbTransaction> BeginAsync(DbConnection connection, IsolationLevel isolationLevel, bool isAsync, CancellationToken token)
    {
        return new ValueTask<DbTransaction>(connection.BeginTransaction(isolationLevel));
    }

    public static ValueTask CommitAsync(DbTransaction transaction, bool isAsync, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        transaction.Commit();

        return default;
    }

    public static ValueTask RollbackAsync(DbTransaction transaction, bool isAsync, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        transaction.Rollback();

        return default;
    }

    public static ValueTask DisposeAsync(DbTransaction transaction, bool isAsync)
    {
        transaction.Dispose();

        return default;
    }

    public static ValueTask DisposeAsync(DbConnection connection, bool isAsync)
    {
        connection.Dispose();

        return default;
    }

    public static ValueTask DisposeAsync(DbCommand command, bool isAsync)
    {
        command.Dispose();

        return default;
    }

    public static ValueTask DisposeAsync(DbDataReader reader, bool isAsync)
    {
        reader.Dispose();

        return default;
    }

#else

    public static ValueTask<DbTransaction> BeginAsync(DbConnection connection, IsolationLevel isolationLevel, bool isAsync, CancellationToken token)
    {
        return isAsync
            ? connection.BeginTransactionAsync(isolationLevel, token)
            : new ValueTask<DbTransaction>(connection.BeginTransaction(isolationLevel));
    }

    public static ValueTask CommitAsync(DbTransaction transaction, bool isAsync, CancellationToken token)
    {
        if (isAsync)
        {
            return new ValueTask(transaction.CommitAsync(token));
        }

        transaction.Commit();

        return default;
    }

    public static ValueTask RollbackAsync(DbTransaction transaction, bool isAsync, CancellationToken token)
    {
        if (isAsync)
        {
            return new ValueTask(transaction.RollbackAsync(token));
        }

        transaction.Rollback();

        return default;
    }

    public static ValueTask DisposeAsync(DbTransaction transaction, bool isAsync)
    {
        if (isAsync)
        {
            return transaction.DisposeAsync();
        }

        transaction.Dispose();

        return default;
    }

    public static ValueTask DisposeAsync(DbConnection connection, bool isAsync)
    {
        if (isAsync)
        {
            return connection.DisposeAsync();
        }

        connection.Dispose();

        return default;
    }

    public static ValueTask DisposeAsync(DbCommand command, bool isAsync)
    {
        if (isAsync)
        {
            return command.DisposeAsync();
        }

        command.Dispose();

        return default;
    }

    public static ValueTask DisposeAsync(DbDataReader reader, bool isAsync)
    {
        if (isAsync)
        {
            return reader.DisposeAsync();
        }

        reader.Dispose();

        return default;
    }

#endif
}
