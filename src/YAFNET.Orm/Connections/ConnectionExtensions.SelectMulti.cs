// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;

using YAF.Orm.Execution;
using YAF.Orm.Reading;

namespace YAF.Orm;

/// <content>
/// Reads several entities in each row.
/// </content>
public static partial class ConnectionExtensions
{
    /// <summary>
    /// Reads several entities in each row of a query with joins. A class that is there twice is the first and the second table of this
    /// class.
    /// </summary>
    /// <typeparam name="T1">The class of the first entity.</typeparam>
    /// <typeparam name="T2">The class of the second entity.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. If it selects nothing, all columns of the entities are selected; otherwise it has to select the
    /// whole entities in the same order. It is not changed.</param>
    /// <returns>The rows. An entity without a match in an outer join has only default values, it is not null.</returns>
    public static List<(T1, T2)> SelectMulti<T1, T2>(this IDbConnection db, Query query)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadAsync<(T1, T2)>(
            ReadStatements.ForEntities(executor.Dialect, query, typeof(T1), typeof(T2)),
            RowShape.Entities).GetResult();
    }

    /// <summary>
    /// Reads several entities in each row of a query with joins. A class that is there twice is the first and the second table of this
    /// class.
    /// </summary>
    /// <typeparam name="T1">The class of the first entity.</typeparam>
    /// <typeparam name="T2">The class of the second entity.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. If it selects nothing, all columns of the entities are selected; otherwise it has to select the
    /// whole entities in the same order. It is not changed.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The rows. An entity without a match in an outer join has only default values, it is not null.</returns>
    public static async Task<List<(T1, T2)>> SelectMultiAsync<T1, T2>(this IDbConnection db, Query query, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadAsync<(T1, T2)>(
            ReadStatements.ForEntities(executor.Dialect, query, typeof(T1), typeof(T2)),
            RowShape.Entities).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads several entities in each row of a query with joins. A class that is there twice is the first and the second table of this
    /// class.
    /// </summary>
    /// <typeparam name="T1">The class of the first entity.</typeparam>
    /// <typeparam name="T2">The class of the second entity.</typeparam>
    /// <typeparam name="T3">The class of the third entity.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. If it selects nothing, all columns of the entities are selected; otherwise it has to select the
    /// whole entities in the same order. It is not changed.</param>
    /// <returns>The rows. An entity without a match in an outer join has only default values, it is not null.</returns>
    public static List<(T1, T2, T3)> SelectMulti<T1, T2, T3>(this IDbConnection db, Query query)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadAsync<(T1, T2, T3)>(
            ReadStatements.ForEntities(executor.Dialect, query, typeof(T1), typeof(T2), typeof(T3)),
            RowShape.Entities).GetResult();
    }

    /// <summary>
    /// Reads several entities in each row of a query with joins. A class that is there twice is the first and the second table of this
    /// class.
    /// </summary>
    /// <typeparam name="T1">The class of the first entity.</typeparam>
    /// <typeparam name="T2">The class of the second entity.</typeparam>
    /// <typeparam name="T3">The class of the third entity.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. If it selects nothing, all columns of the entities are selected; otherwise it has to select the
    /// whole entities in the same order. It is not changed.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The rows. An entity without a match in an outer join has only default values, it is not null.</returns>
    public static async Task<List<(T1, T2, T3)>> SelectMultiAsync<T1, T2, T3>(
        this IDbConnection db,
        Query query,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadAsync<(T1, T2, T3)>(
            ReadStatements.ForEntities(executor.Dialect, query, typeof(T1), typeof(T2), typeof(T3)),
            RowShape.Entities).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads several entities in each row of a query with joins. A class that is there twice is the first and the second table of this
    /// class.
    /// </summary>
    /// <typeparam name="T1">The class of the first entity.</typeparam>
    /// <typeparam name="T2">The class of the second entity.</typeparam>
    /// <typeparam name="T3">The class of the third entity.</typeparam>
    /// <typeparam name="T4">The class of the fourth entity.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. If it selects nothing, all columns of the entities are selected; otherwise it has to select the
    /// whole entities in the same order. It is not changed.</param>
    /// <returns>The rows. An entity without a match in an outer join has only default values, it is not null.</returns>
    public static List<(T1, T2, T3, T4)> SelectMulti<T1, T2, T3, T4>(this IDbConnection db, Query query)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadAsync<(T1, T2, T3, T4)>(
            ReadStatements.ForEntities(executor.Dialect, query, typeof(T1), typeof(T2), typeof(T3), typeof(T4)),
            RowShape.Entities).GetResult();
    }

    /// <summary>
    /// Reads several entities in each row of a query with joins. A class that is there twice is the first and the second table of this
    /// class.
    /// </summary>
    /// <typeparam name="T1">The class of the first entity.</typeparam>
    /// <typeparam name="T2">The class of the second entity.</typeparam>
    /// <typeparam name="T3">The class of the third entity.</typeparam>
    /// <typeparam name="T4">The class of the fourth entity.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. If it selects nothing, all columns of the entities are selected; otherwise it has to select the
    /// whole entities in the same order. It is not changed.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The rows. An entity without a match in an outer join has only default values, it is not null.</returns>
    public static async Task<List<(T1, T2, T3, T4)>> SelectMultiAsync<T1, T2, T3, T4>(
        this IDbConnection db,
        Query query,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadAsync<(T1, T2, T3, T4)>(
            ReadStatements.ForEntities(executor.Dialect, query, typeof(T1), typeof(T2), typeof(T3), typeof(T4)),
            RowShape.Entities).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads several entities in each row of a query with joins. A class that is there twice is the first and the second table of this
    /// class.
    /// </summary>
    /// <typeparam name="T1">The class of the first entity.</typeparam>
    /// <typeparam name="T2">The class of the second entity.</typeparam>
    /// <typeparam name="T3">The class of the third entity.</typeparam>
    /// <typeparam name="T4">The class of the fourth entity.</typeparam>
    /// <typeparam name="T5">The class of the fifth entity.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. If it selects nothing, all columns of the entities are selected; otherwise it has to select the
    /// whole entities in the same order. It is not changed.</param>
    /// <returns>The rows. An entity without a match in an outer join has only default values, it is not null.</returns>
    public static List<(T1, T2, T3, T4, T5)> SelectMulti<T1, T2, T3, T4, T5>(this IDbConnection db, Query query)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadAsync<(T1, T2, T3, T4, T5)>(
            ReadStatements.ForEntities(executor.Dialect, query, typeof(T1), typeof(T2), typeof(T3), typeof(T4), typeof(T5)),
            RowShape.Entities).GetResult();
    }

    /// <summary>
    /// Reads several entities in each row of a query with joins. A class that is there twice is the first and the second table of this
    /// class.
    /// </summary>
    /// <typeparam name="T1">The class of the first entity.</typeparam>
    /// <typeparam name="T2">The class of the second entity.</typeparam>
    /// <typeparam name="T3">The class of the third entity.</typeparam>
    /// <typeparam name="T4">The class of the fourth entity.</typeparam>
    /// <typeparam name="T5">The class of the fifth entity.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. If it selects nothing, all columns of the entities are selected; otherwise it has to select the
    /// whole entities in the same order. It is not changed.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The rows. An entity without a match in an outer join has only default values, it is not null.</returns>
    public static async Task<List<(T1, T2, T3, T4, T5)>> SelectMultiAsync<T1, T2, T3, T4, T5>(
        this IDbConnection db,
        Query query,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadAsync<(T1, T2, T3, T4, T5)>(
            ReadStatements.ForEntities(executor.Dialect, query, typeof(T1), typeof(T2), typeof(T3), typeof(T4), typeof(T5)),
            RowShape.Entities).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads several entities in each row of a query with joins. A class that is there twice is the first and the second table of this
    /// class.
    /// </summary>
    /// <typeparam name="T1">The class of the first entity.</typeparam>
    /// <typeparam name="T2">The class of the second entity.</typeparam>
    /// <typeparam name="T3">The class of the third entity.</typeparam>
    /// <typeparam name="T4">The class of the fourth entity.</typeparam>
    /// <typeparam name="T5">The class of the fifth entity.</typeparam>
    /// <typeparam name="T6">The class of the sixth entity.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. If it selects nothing, all columns of the entities are selected; otherwise it has to select the
    /// whole entities in the same order. It is not changed.</param>
    /// <returns>The rows. An entity without a match in an outer join has only default values, it is not null.</returns>
    public static List<(T1, T2, T3, T4, T5, T6)> SelectMulti<T1, T2, T3, T4, T5, T6>(this IDbConnection db, Query query)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadAsync<(T1, T2, T3, T4, T5, T6)>(
            ReadStatements.ForEntities(executor.Dialect, query, typeof(T1), typeof(T2), typeof(T3), typeof(T4), typeof(T5), typeof(T6)),
            RowShape.Entities).GetResult();
    }

    /// <summary>
    /// Reads several entities in each row of a query with joins. A class that is there twice is the first and the second table of this
    /// class.
    /// </summary>
    /// <typeparam name="T1">The class of the first entity.</typeparam>
    /// <typeparam name="T2">The class of the second entity.</typeparam>
    /// <typeparam name="T3">The class of the third entity.</typeparam>
    /// <typeparam name="T4">The class of the fourth entity.</typeparam>
    /// <typeparam name="T5">The class of the fifth entity.</typeparam>
    /// <typeparam name="T6">The class of the sixth entity.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query. If it selects nothing, all columns of the entities are selected; otherwise it has to select the
    /// whole entities in the same order. It is not changed.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The rows. An entity without a match in an outer join has only default values, it is not null.</returns>
    public static async Task<List<(T1, T2, T3, T4, T5, T6)>> SelectMultiAsync<T1, T2, T3, T4, T5, T6>(
        this IDbConnection db,
        Query query,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadAsync<(T1, T2, T3, T4, T5, T6)>(
            ReadStatements.ForEntities(executor.Dialect, query, typeof(T1), typeof(T2), typeof(T3), typeof(T4), typeof(T5), typeof(T6)),
            RowShape.Entities).ConfigureAwait(false);
    }
}
