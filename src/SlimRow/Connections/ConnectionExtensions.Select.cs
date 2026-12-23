// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

using SlimRow.Execution;
using SlimRow.Reading;

namespace SlimRow;

/// <content>
/// Reads several rows.
/// </content>
public static partial class ConnectionExtensions
{
    /// <summary>
    /// Reads the rows of a table.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="where">The condition, or null for all rows.</param>
    /// <returns>The rows.</returns>
    public static List<T> Select<T>(this IDbConnection db, Expression<Func<T, bool>>? where = null)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadAsync<T>(ReadStatements.Where(executor.Dialect, where).ToSql()).GetResult();
    }

    /// <summary>
    /// Reads the rows of a table.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="where">The condition, or null for all rows.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The rows.</returns>
    public static async Task<List<T>> SelectAsync<T>(
        this IDbConnection db,
        Expression<Func<T, bool>>? where = null,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadAsync<T>(ReadStatements.Where(executor.Dialect, where).ToSql()).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the rows of a query as its main class.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. It is not changed.</param>
    /// <returns>The rows.</returns>
    public static List<T> Select<T>(this IDbConnection db, Query<T> query)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadAsync<T>(ReadStatements.ForRows(executor.Dialect, query, typeof(T))).GetResult();
    }

    /// <summary>
    /// Reads the rows of a query as its main class.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. It is not changed.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The rows.</returns>
    public static async Task<List<T>> SelectAsync<T>(this IDbConnection db, Query<T> query, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadAsync<T>(ReadStatements.ForRows(executor.Dialect, query, typeof(T))).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the rows of a query. If the query selects nothing and T is the class of a joined table, the columns of this table are
    /// selected.
    /// </summary>
    /// <typeparam name="T">A class whose properties have the names of the columns, a tuple with a value for each column, a single value, or dynamic.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. It is not changed.</param>
    /// <returns>The rows.</returns>
    public static List<T> Select<T>(this IDbConnection db, Query query)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadAsync<T>(ReadStatements.ForRows(executor.Dialect, query, typeof(T))).GetResult();
    }

    /// <summary>
    /// Reads the rows of a query. If the query selects nothing and T is the class of a joined table, the columns of this table are
    /// selected.
    /// </summary>
    /// <typeparam name="T">A class whose properties have the names of the columns, a tuple with a value for each column, a single value, or dynamic.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. It is not changed.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The rows.</returns>
    public static async Task<List<T>> SelectAsync<T>(this IDbConnection db, Query query, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadAsync<T>(ReadStatements.ForRows(executor.Dialect, query, typeof(T))).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the rows of a SQL text.
    /// </summary>
    /// <typeparam name="T">A class whose properties have the names of the columns, a tuple with a value for each column, a single value, or dynamic.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="sql">The SQL. A value is written as @name.</param>
    /// <param name="parameters">The values: an object with a property for each name, or a dictionary.</param>
    /// <returns>The rows.</returns>
    public static List<T> Select<T>(this IDbConnection db, string sql, object? parameters = null)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadAsync<T>(ReadStatements.ForText(executor.Dialect, sql, parameters)).GetResult();
    }

    /// <summary>
    /// Reads the rows of a SQL text.
    /// </summary>
    /// <typeparam name="T">A class whose properties have the names of the columns, a tuple with a value for each column, a single value, or dynamic.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="sql">The SQL. A value is written as @name.</param>
    /// <param name="parameters">The values: an object with a property for each name, or a dictionary.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The rows.</returns>
    public static async Task<List<T>> SelectAsync<T>(
        this IDbConnection db,
        string sql,
        object? parameters = null,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadAsync<T>(ReadStatements.ForText(executor.Dialect, sql, parameters)).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the rows in which each column has the value of the property with the same name.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="values">An object, for example new { BoardID = 1, Name = name }. A null finds the rows without a value.</param>
    /// <returns>The rows.</returns>
    public static List<T> Where<T>(this IDbConnection db, object values)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadAsync<T>(ReadStatements.WhereEqual<T>(executor.Dialect, values).ToSql()).GetResult();
    }

    /// <summary>
    /// Reads the rows in which each column has the value of the property with the same name.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="values">An object, for example new { BoardID = 1, Name = name }. A null finds the rows without a value.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The rows.</returns>
    public static async Task<List<T>> WhereAsync<T>(this IDbConnection db, object values, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadAsync<T>(ReadStatements.WhereEqual<T>(executor.Dialect, values).ToSql()).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the rows with the given keys.
    /// </summary>
    /// <typeparam name="T">The class of the table. It must have a key with one column.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="ids">The keys. Without a key no statement runs.</param>
    /// <returns>The rows that were found, in no fixed order.</returns>
    public static List<T> SelectByIds<T>(this IDbConnection db, IEnumerable ids)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadByIdsAsync<T>(ids).GetResult();
    }

    /// <summary>
    /// Reads the rows with the given keys.
    /// </summary>
    /// <typeparam name="T">The class of the table. It must have a key with one column.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="ids">The keys. Without a key no statement runs.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The rows that were found, in no fixed order.</returns>
    public static async Task<List<T>> SelectByIdsAsync<T>(this IDbConnection db, IEnumerable ids, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadByIdsAsync<T>(ids).ConfigureAwait(false);
    }
}
