// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Data;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

using SlimRow.Execution;
using SlimRow.Reading;

namespace SlimRow;

/// <content>
/// Reads entities with their navigation properties.
/// </content>
public static partial class ConnectionExtensions
{
    /// <summary>
    /// Reads the rows of a table and fills the properties with the Reference attribute, one level deep and with one query for each
    /// property.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="where">The condition, or null for all rows.</param>
    /// <returns>The rows.</returns>
    public static List<T> LoadSelect<T>(this IDbConnection db, Expression<Func<T, bool>>? where = null)
        where T : class
    {
        var executor = CommandExecutor.Sync(db);

        return executor.LoadAsync<T>(ReadStatements.Where(executor.Dialect, where).ToSql()).GetResult();
    }

    /// <summary>
    /// Reads the rows of a table and fills the properties with the Reference attribute, one level deep and with one query for each
    /// property.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="where">The condition, or null for all rows.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The rows.</returns>
    public static async Task<List<T>> LoadSelectAsync<T>(
        this IDbConnection db,
        Expression<Func<T, bool>>? where = null,
        CancellationToken token = default)
        where T : class
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.LoadAsync<T>(ReadStatements.Where(executor.Dialect, where).ToSql()).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the rows of a query and fills the properties with the Reference attribute, one level deep and with one query for each
    /// property.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. It is not changed.</param>
    /// <returns>The rows.</returns>
    public static List<T> LoadSelect<T>(this IDbConnection db, Query query)
        where T : class
    {
        var executor = CommandExecutor.Sync(db);

        return executor.LoadAsync<T>(ReadStatements.ForRows(executor.Dialect, query, typeof(T))).GetResult();
    }

    /// <summary>
    /// Reads the rows of a query and fills the properties with the Reference attribute, one level deep and with one query for each
    /// property.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. It is not changed.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The rows.</returns>
    public static async Task<List<T>> LoadSelectAsync<T>(this IDbConnection db, Query query, CancellationToken token = default)
        where T : class
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.LoadAsync<T>(ReadStatements.ForRows(executor.Dialect, query, typeof(T))).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the row with a key and fills the properties with the Reference attribute, one level deep and with one query for each
    /// property.
    /// </summary>
    /// <typeparam name="T">The class of the table. It must have a key with one column.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="id">The key.</param>
    /// <returns>The row, or null if there is none.</returns>
    public static T? LoadSingleById<T>(this IDbConnection db, object id)
        where T : class
    {
        var executor = CommandExecutor.Sync(db);

        return executor.LoadByIdAsync<T>(id).GetResult();
    }

    /// <summary>
    /// Reads the row with a key and fills the properties with the Reference attribute, one level deep and with one query for each
    /// property.
    /// </summary>
    /// <typeparam name="T">The class of the table. It must have a key with one column.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="id">The key.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The row, or null if there is none.</returns>
    public static async Task<T?> LoadSingleByIdAsync<T>(this IDbConnection db, object id, CancellationToken token = default)
        where T : class
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.LoadByIdAsync<T>(id).ConfigureAwait(false);
    }
}
