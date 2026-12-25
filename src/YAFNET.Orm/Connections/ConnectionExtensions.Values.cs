// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

using YAF.Orm.Execution;
using YAF.Orm.Reading;

namespace YAF.Orm;

/// <content>
/// Reads values.
/// </content>
public static partial class ConnectionExtensions
{
    /// <summary>
    /// Reads the first column of a query.
    /// </summary>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. It is not changed.</param>
    /// <returns>The values.</returns>
    public static List<T> Column<T>(this IDbConnection db, Query query)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadAsync<T>(ReadStatements.ForRows(executor.Dialect, query, typeof(object)), RowShape.FirstColumns).GetResult();
    }

    /// <summary>
    /// Reads the first column of a query.
    /// </summary>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. It is not changed.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The values.</returns>
    public static async Task<List<T>> ColumnAsync<T>(this IDbConnection db, Query query, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadAsync<T>(ReadStatements.ForRows(executor.Dialect, query, typeof(object)), RowShape.FirstColumns).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the first column of a SQL text.
    /// </summary>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="sql">The SQL. A value is written as @name.</param>
    /// <param name="parameters">The values: an object with a property for each name, or a dictionary.</param>
    /// <returns>The values.</returns>
    public static List<T> Column<T>(this IDbConnection db, string sql, object? parameters = null)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadAsync<T>(ReadStatements.ForText(executor.Dialect, sql, parameters), RowShape.FirstColumns).GetResult();
    }

    /// <summary>
    /// Reads the first column of a SQL text.
    /// </summary>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="sql">The SQL. A value is written as @name.</param>
    /// <param name="parameters">The values: an object with a property for each name, or a dictionary.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The values.</returns>
    public static async Task<List<T>> ColumnAsync<T>(
        this IDbConnection db,
        string sql,
        object? parameters = null,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadAsync<T>(ReadStatements.ForText(executor.Dialect, sql, parameters), RowShape.FirstColumns).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the different values in the first column of a query. The SQL is not changed, so paging counts the rows and not the values.
    /// </summary>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. It is not changed.</param>
    /// <returns>The different values.</returns>
    public static HashSet<T> ColumnDistinct<T>(this IDbConnection db, Query query)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadSetAsync<T>(ReadStatements.ForRows(executor.Dialect, query, typeof(object))).GetResult();
    }

    /// <summary>
    /// Reads the different values in the first column of a query. The SQL is not changed, so paging counts the rows and not the values.
    /// </summary>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. It is not changed.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The different values.</returns>
    public static async Task<HashSet<T>> ColumnDistinctAsync<T>(this IDbConnection db, Query query, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadSetAsync<T>(ReadStatements.ForRows(executor.Dialect, query, typeof(object))).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the different values in the first column of a SQL text. The SQL is not changed, so paging counts the rows and not the
    /// values.
    /// </summary>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="sql">The SQL. A value is written as @name.</param>
    /// <param name="parameters">The values: an object with a property for each name, or a dictionary.</param>
    /// <returns>The different values.</returns>
    public static HashSet<T> ColumnDistinct<T>(this IDbConnection db, string sql, object? parameters = null)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadSetAsync<T>(ReadStatements.ForText(executor.Dialect, sql, parameters)).GetResult();
    }

    /// <summary>
    /// Reads the different values in the first column of a SQL text. The SQL is not changed, so paging counts the rows and not the
    /// values.
    /// </summary>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="sql">The SQL. A value is written as @name.</param>
    /// <param name="parameters">The values: an object with a property for each name, or a dictionary.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The different values.</returns>
    public static async Task<HashSet<T>> ColumnDistinctAsync<T>(
        this IDbConnection db,
        string sql,
        object? parameters = null,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadSetAsync<T>(ReadStatements.ForText(executor.Dialect, sql, parameters)).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the first two columns of a query as keys and values.
    /// </summary>
    /// <typeparam name="TKey">The type of the first column.</typeparam>
    /// <typeparam name="TValue">The type of the second column.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. It is not changed.</param>
    /// <returns>The values by their key. A key that is there twice, or is NULL, throws an exception.</returns>
    public static Dictionary<TKey, TValue> Dictionary<TKey, TValue>(this IDbConnection db, Query query)
        where TKey : notnull
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadDictionaryAsync<TKey, TValue>(ReadStatements.ForRows(executor.Dialect, query, typeof(object))).GetResult();
    }

    /// <summary>
    /// Reads the first two columns of a query as keys and values.
    /// </summary>
    /// <typeparam name="TKey">The type of the first column.</typeparam>
    /// <typeparam name="TValue">The type of the second column.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. It is not changed.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The values by their key. A key that is there twice, or is NULL, throws an exception.</returns>
    public static async Task<Dictionary<TKey, TValue>> DictionaryAsync<TKey, TValue>(
        this IDbConnection db,
        Query query,
        CancellationToken token = default)
        where TKey : notnull
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadDictionaryAsync<TKey, TValue>(ReadStatements.ForRows(executor.Dialect, query, typeof(object))).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the first two columns of a SQL text as keys and values.
    /// </summary>
    /// <typeparam name="TKey">The type of the first column.</typeparam>
    /// <typeparam name="TValue">The type of the second column.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="sql">The SQL. A value is written as @name.</param>
    /// <param name="parameters">The values: an object with a property for each name, or a dictionary.</param>
    /// <returns>The values by their key. A key that is there twice, or is NULL, throws an exception.</returns>
    public static Dictionary<TKey, TValue> Dictionary<TKey, TValue>(this IDbConnection db, string sql, object? parameters = null)
        where TKey : notnull
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadDictionaryAsync<TKey, TValue>(ReadStatements.ForText(executor.Dialect, sql, parameters)).GetResult();
    }

    /// <summary>
    /// Reads the first two columns of a SQL text as keys and values.
    /// </summary>
    /// <typeparam name="TKey">The type of the first column.</typeparam>
    /// <typeparam name="TValue">The type of the second column.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="sql">The SQL. A value is written as @name.</param>
    /// <param name="parameters">The values: an object with a property for each name, or a dictionary.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The values by their key. A key that is there twice, or is NULL, throws an exception.</returns>
    public static async Task<Dictionary<TKey, TValue>> DictionaryAsync<TKey, TValue>(
        this IDbConnection db,
        string sql,
        object? parameters = null,
        CancellationToken token = default)
        where TKey : notnull
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadDictionaryAsync<TKey, TValue>(ReadStatements.ForText(executor.Dialect, sql, parameters)).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the first two columns of a query as keys and values. A key can have several values.
    /// </summary>
    /// <typeparam name="TKey">The type of the first column.</typeparam>
    /// <typeparam name="TValue">The type of the second column.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. It is not changed.</param>
    /// <returns>All values of each key.</returns>
    public static ILookup<TKey, TValue> Lookup<TKey, TValue>(this IDbConnection db, Query query)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadLookupAsync<TKey, TValue>(ReadStatements.ForRows(executor.Dialect, query, typeof(object))).GetResult();
    }

    /// <summary>
    /// Reads the first two columns of a query as keys and values. A key can have several values.
    /// </summary>
    /// <typeparam name="TKey">The type of the first column.</typeparam>
    /// <typeparam name="TValue">The type of the second column.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. It is not changed.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>All values of each key.</returns>
    public static async Task<ILookup<TKey, TValue>> LookupAsync<TKey, TValue>(
        this IDbConnection db,
        Query query,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadLookupAsync<TKey, TValue>(ReadStatements.ForRows(executor.Dialect, query, typeof(object))).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the first two columns of a SQL text as keys and values. A key can have several values.
    /// </summary>
    /// <typeparam name="TKey">The type of the first column.</typeparam>
    /// <typeparam name="TValue">The type of the second column.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="sql">The SQL. A value is written as @name.</param>
    /// <param name="parameters">The values: an object with a property for each name, or a dictionary.</param>
    /// <returns>All values of each key.</returns>
    public static ILookup<TKey, TValue> Lookup<TKey, TValue>(this IDbConnection db, string sql, object? parameters = null)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadLookupAsync<TKey, TValue>(ReadStatements.ForText(executor.Dialect, sql, parameters)).GetResult();
    }

    /// <summary>
    /// Reads the first two columns of a SQL text as keys and values. A key can have several values.
    /// </summary>
    /// <typeparam name="TKey">The type of the first column.</typeparam>
    /// <typeparam name="TValue">The type of the second column.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="sql">The SQL. A value is written as @name.</param>
    /// <param name="parameters">The values: an object with a property for each name, or a dictionary.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>All values of each key.</returns>
    public static async Task<ILookup<TKey, TValue>> LookupAsync<TKey, TValue>(
        this IDbConnection db,
        string sql,
        object? parameters = null,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadLookupAsync<TKey, TValue>(ReadStatements.ForText(executor.Dialect, sql, parameters)).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the first column in the first row of a query.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. It is not changed.</param>
    /// <returns>The value, or the default value of the type if it is NULL or if there is no row.</returns>
    public static T? Scalar<T>(this IDbConnection db, Query query)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadFirstOrDefaultAsync<T>(ReadStatements.ForRows(executor.Dialect, query, typeof(object), true), RowShape.FirstColumns).GetResult();
    }

    /// <summary>
    /// Reads the first column in the first row of a query.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. It is not changed.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The value, or the default value of the type if it is NULL or if there is no row.</returns>
    public static async Task<T?> ScalarAsync<T>(this IDbConnection db, Query query, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadFirstOrDefaultAsync<T>(ReadStatements.ForRows(executor.Dialect, query, typeof(object), true), RowShape.FirstColumns).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the first column in the first row of a SQL text.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="sql">The SQL. A value is written as @name.</param>
    /// <param name="parameters">The values: an object with a property for each name, or a dictionary.</param>
    /// <returns>
    /// The value, or the default value of the type if it is NULL, if there is no row, or if the statement has no result, for example ALTER DATABASE.
    /// </returns>
    public static T? Scalar<T>(this IDbConnection db, string sql, object? parameters = null)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadFirstOrDefaultAsync<T>(ReadStatements.ForText(executor.Dialect, sql, parameters), RowShape.FirstColumnsIfAny).GetResult();
    }

    /// <summary>
    /// Reads the first column in the first row of a SQL text.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="sql">The SQL. A value is written as @name.</param>
    /// <param name="parameters">The values: an object with a property for each name, or a dictionary.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>
    /// The value, or the default value of the type if it is NULL, if there is no row, or if the statement has no result, for example ALTER DATABASE.
    /// </returns>
    public static async Task<T?> ScalarAsync<T>(
        this IDbConnection db,
        string sql,
        object? parameters = null,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadFirstOrDefaultAsync<T>(ReadStatements.ForText(executor.Dialect, sql, parameters), RowShape.FirstColumnsIfAny).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads one value of a table.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <typeparam name="TResult">The type of the value.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="value">The value, for example x => Sql.Max(x.Position).</param>
    /// <param name="where">The condition, or null for all rows.</param>
    /// <returns>The value, or the default value of the type if it is NULL or if there is no row.</returns>
    public static TResult? Scalar<T, TResult>(
        this IDbConnection db,
        Expression<Func<T, TResult>> value,
        Expression<Func<T, bool>>? where = null)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadFirstOrDefaultAsync<TResult>(
            ReadStatements.ForRows(executor.Dialect, ReadStatements.Where(executor.Dialect, where).SetSelect(value, false), typeof(T), true),
            RowShape.FirstColumns).GetResult();
    }

    /// <summary>
    /// Reads one value of a table.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <typeparam name="TResult">The type of the value.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="value">The value, for example x => Sql.Max(x.Position).</param>
    /// <param name="where">The condition, or null for all rows.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The value, or the default value of the type if it is NULL or if there is no row.</returns>
    public static async Task<TResult?> ScalarAsync<T, TResult>(
        this IDbConnection db,
        Expression<Func<T, TResult>> value,
        Expression<Func<T, bool>>? where = null,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadFirstOrDefaultAsync<TResult>(
            ReadStatements.ForRows(executor.Dialect, ReadStatements.Where(executor.Dialect, where).SetSelect(value, false), typeof(T), true),
            RowShape.FirstColumns).ConfigureAwait(false);
    }

    /// <summary>
    /// Counts the rows of a table.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="where">The condition, or null for all rows.</param>
    /// <returns>The number of rows.</returns>
    public static long Count<T>(this IDbConnection db, Expression<Func<T, bool>>? where = null)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.CountAsync(ReadStatements.Where(executor.Dialect, where)).GetResult();
    }

    /// <summary>
    /// Counts the rows of a table.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="where">The condition, or null for all rows.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The number of rows.</returns>
    public static async Task<long> CountAsync<T>(
        this IDbConnection db,
        Expression<Func<T, bool>>? where = null,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.CountAsync(ReadStatements.Where(executor.Dialect, where)).ConfigureAwait(false);
    }

    /// <summary>
    /// Counts the rows of a query. With paging it counts the rows of the page. If the columns are selected with a text, each of them needs a
    /// name that is there only once.
    /// </summary>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. It is not changed.</param>
    /// <returns>The number of rows.</returns>
    public static long RowCount(this IDbConnection db, Query query)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.CountAsync(query).GetResult();
    }

    /// <summary>
    /// Counts the rows of a query. With paging it counts the rows of the page. If the columns are selected with a text, each of them needs a
    /// name that is there only once.
    /// </summary>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. It is not changed.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The number of rows.</returns>
    public static async Task<long> RowCountAsync(this IDbConnection db, Query query, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.CountAsync(query).ConfigureAwait(false);
    }

    /// <summary>
    /// Checks if a table has a row.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="where">The condition, or null for all rows.</param>
    /// <returns>True if there is a row.</returns>
    public static bool Exists<T>(this IDbConnection db, Expression<Func<T, bool>>? where = null)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ExistsAsync(ReadStatements.Where(executor.Dialect, where)).GetResult();
    }

    /// <summary>
    /// Checks if a table has a row.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="where">The condition, or null for all rows.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>True if there is a row.</returns>
    public static async Task<bool> ExistsAsync<T>(
        this IDbConnection db,
        Expression<Func<T, bool>>? where = null,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ExistsAsync(ReadStatements.Where(executor.Dialect, where)).ConfigureAwait(false);
    }

    /// <summary>
    /// Checks if a query has a row.
    /// </summary>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. It is not changed.</param>
    /// <returns>True if there is a row.</returns>
    public static bool Exists(this IDbConnection db, Query query)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ExistsAsync(query).GetResult();
    }

    /// <summary>
    /// Checks if a query has a row.
    /// </summary>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. It is not changed.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>True if there is a row.</returns>
    public static async Task<bool> ExistsAsync(this IDbConnection db, Query query, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ExistsAsync(query).ConfigureAwait(false);
    }
}
