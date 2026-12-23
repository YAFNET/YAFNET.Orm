// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Data;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

using SlimRow.Execution;
using SlimRow.Reading;

namespace SlimRow;

/// <content>
/// Reads one row.
/// </content>
public static partial class ConnectionExtensions
{
    /// <summary>
    /// Reads the first row of a table.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="where">The condition, or null for all rows.</param>
    /// <returns>The first row, or null (the default value of a value type) if there is none.</returns>
    public static T? Single<T>(this IDbConnection db, Expression<Func<T, bool>>? where = null)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadFirstOrDefaultAsync<T>(ReadStatements.ForRows(executor.Dialect, ReadStatements.Where(executor.Dialect, where), typeof(T), true)).GetResult();
    }

    /// <summary>
    /// Reads the first row of a table.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="where">The condition, or null for all rows.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The first row, or null (the default value of a value type) if there is none.</returns>
    public static async Task<T?> SingleAsync<T>(
        this IDbConnection db,
        Expression<Func<T, bool>>? where = null,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadFirstOrDefaultAsync<T>(ReadStatements.ForRows(executor.Dialect, ReadStatements.Where(executor.Dialect, where), typeof(T), true)).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the first row of a query as its main class.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. It is not changed.</param>
    /// <returns>The first row, or null (the default value of a value type) if there is none.</returns>
    public static T? Single<T>(this IDbConnection db, Query<T> query)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadFirstOrDefaultAsync<T>(ReadStatements.ForRows(executor.Dialect, query, typeof(T), true)).GetResult();
    }

    /// <summary>
    /// Reads the first row of a query as its main class.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. It is not changed.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The first row, or null (the default value of a value type) if there is none.</returns>
    public static async Task<T?> SingleAsync<T>(this IDbConnection db, Query<T> query, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadFirstOrDefaultAsync<T>(ReadStatements.ForRows(executor.Dialect, query, typeof(T), true)).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the first row of a query. The columns are matched as in Select.
    /// </summary>
    /// <typeparam name="T">A class whose properties have the names of the columns, a tuple with a value for each column, a single value, or dynamic.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. It is not changed.</param>
    /// <returns>The first row, or null (the default value of a value type) if there is none.</returns>
    public static T? Single<T>(this IDbConnection db, Query query)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadFirstOrDefaultAsync<T>(ReadStatements.ForRows(executor.Dialect, query, typeof(T), true)).GetResult();
    }

    /// <summary>
    /// Reads the first row of a query. The columns are matched as in Select.
    /// </summary>
    /// <typeparam name="T">A class whose properties have the names of the columns, a tuple with a value for each column, a single value, or dynamic.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. It is not changed.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The first row, or null (the default value of a value type) if there is none.</returns>
    public static async Task<T?> SingleAsync<T>(this IDbConnection db, Query query, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadFirstOrDefaultAsync<T>(ReadStatements.ForRows(executor.Dialect, query, typeof(T), true)).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the first row of a SQL text.
    /// </summary>
    /// <typeparam name="T">A class whose properties have the names of the columns, a tuple with a value for each column, a single value, or dynamic.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="sql">The SQL. A value is written as @name.</param>
    /// <param name="parameters">The values: an object with a property for each name, or a dictionary.</param>
    /// <returns>The first row, or null (the default value of a value type) if there is none.</returns>
    public static T? Single<T>(this IDbConnection db, string sql, object? parameters = null)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadFirstOrDefaultAsync<T>(ReadStatements.ForText(executor.Dialect, sql, parameters)).GetResult();
    }

    /// <summary>
    /// Reads the first row of a SQL text.
    /// </summary>
    /// <typeparam name="T">A class whose properties have the names of the columns, a tuple with a value for each column, a single value, or dynamic.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="sql">The SQL. A value is written as @name.</param>
    /// <param name="parameters">The values: an object with a property for each name, or a dictionary.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The first row, or null (the default value of a value type) if there is none.</returns>
    public static async Task<T?> SingleAsync<T>(
        this IDbConnection db,
        string sql,
        object? parameters = null,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadFirstOrDefaultAsync<T>(ReadStatements.ForText(executor.Dialect, sql, parameters)).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the row with a key.
    /// </summary>
    /// <typeparam name="T">The class of the table. It must have a key with one column.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="id">The key.</param>
    /// <returns>The row, or null if there is none.</returns>
    public static T? SingleById<T>(this IDbConnection db, object id)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadFirstOrDefaultAsync<T>(ReadStatements.ById<T>(executor.Dialect, id).ToSql()).GetResult();
    }

    /// <summary>
    /// Reads the row with a key.
    /// </summary>
    /// <typeparam name="T">The class of the table. It must have a key with one column.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="id">The key.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The row, or null if there is none.</returns>
    public static async Task<T?> SingleByIdAsync<T>(this IDbConnection db, object id, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadFirstOrDefaultAsync<T>(ReadStatements.ById<T>(executor.Dialect, id).ToSql()).ConfigureAwait(false);
    }
}
