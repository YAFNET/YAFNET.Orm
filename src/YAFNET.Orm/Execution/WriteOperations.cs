// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;

using YAF.Orm.Models;
using YAF.Orm.Reading;
using YAF.Orm.Text;

namespace YAF.Orm.Execution;

/// <summary>
/// The writing methods.
/// </summary>
internal static class WriteOperations
{
    /// <summary>
    /// Inserts a row and gets the generated key, or the number of rows.
    /// </summary>
    public static async ValueTask<long> InsertAsync<T>(this CommandExecutor executor, T entity, bool selectIdentity)
        where T : class
    {
        var statement = new StatementBuilder(executor.Dialect).Insert(entity, selectIdentity);

        if (!selectIdentity || EntityModel.For<T>().AutoIncrement == null)
        {
            return await executor.ExecuteAsync(statement).ConfigureAwait(false);
        }

        var (isFound, id) = await executor.ReadFirstAsync<long>(statement, RowShape.FirstColumns).ConfigureAwait(false);

        return isFound ? id : throw new InvalidOperationException($"The database returned no key for the new row of {EntityModel.For<T>().Name}.");
    }

    public static ValueTask<int> InsertAllAsync<T>(this CommandExecutor executor, IEnumerable<T> entities)
        where T : class
    {
        return executor.ExecuteAllAsync(new StatementBuilder(executor.Dialect).InsertAll(Guard.NotNull(entities, nameof(entities))));
    }

    public static ValueTask<int> BulkInsertAsync<T>(this CommandExecutor executor, IEnumerable<T> entities)
        where T : class
    {
        return executor.ExecuteAllAsync(new StatementBuilder(executor.Dialect).BulkInsert(entities));
    }

    /// <summary>
    /// Inserts rows with the bulk copy of the driver. Without one, or without a column to write, it is the same as BulkInsert.
    /// </summary>
    public static async ValueTask<int> BulkCopyAsync<T>(this CommandExecutor executor, IEnumerable<T> entities)
        where T : class
    {
        Guard.NotNull(entities, nameof(entities));
        using var rows = new BulkCopyRows(executor.Dialect, EntityModel.For<T>(), entities);

        return rows.Columns.Count > 0 && executor.Dialect.GetBulkCopyText(rows) is { } text
            ? await executor.RunInTransactionAsync(() => executor.BulkCopyAsync(text, rows)).ConfigureAwait(false)
            : await executor.BulkInsertAsync(entities).ConfigureAwait(false);
    }

    /// <summary>
    /// Runs a statement that is null if there is nothing to change.
    /// </summary>
    public static async ValueTask<int> ExecuteOptionalAsync(this CommandExecutor executor, SqlStatement? statement)
    {
        return statement == null ? 0 : await executor.ExecuteAsync(statement).ConfigureAwait(false);
    }

    /// <summary>
    /// Updates the rows of a condition, or inserts a row if there are none.
    /// </summary>
    /// <returns>True if a row was inserted.</returns>
    public static async ValueTask<bool> UpsertAsync<T>(this CommandExecutor executor, T entity, Expression<Func<T, bool>> where)
        where T : class
    {
        var update = new StatementBuilder(executor.Dialect).Update(entity, Guard.NotNull(where, nameof(where)));
        var isKnown = await executor.UpdateOrFindAsync(update, () => ReadStatements.Where(executor.Dialect, where)).ConfigureAwait(false);

        return !isKnown && await executor.InsertRowAsync(entity).ConfigureAwait(false);
    }

    /// <summary>
    /// Updates the row with the key of the entity, or inserts it. An entity without a generated key yet is inserted at once.
    /// </summary>
    /// <returns>True if a row was inserted.</returns>
    public static async ValueTask<bool> UpsertAsync<T>(this CommandExecutor executor, T entity)
        where T : class
    {
        var model = EntityModel.For<T>();
        var isKnown = !IsNew(model, Guard.NotNull(entity, nameof(entity)))
                      && await executor.UpdateOrFindAsync(new StatementBuilder(executor.Dialect).Update(entity), FindEntity).ConfigureAwait(false);

        return !isKnown && await executor.InsertRowAsync(entity).ConfigureAwait(false);

        Query<T> FindEntity()
        {
            var condition = Expressions.Operand.OfText(KeyCondition.MatchEntity(executor.Dialect, model, entity), typeof(bool));

            return executor.Dialect.From<T>().AddWhere(condition, false);
        }
    }

    public static ValueTask<int> ExecuteTextAsync(this CommandExecutor executor, string sql, object? parameters, Action<DbCommand>? prepare = null)
    {
        return executor.ExecuteAsync(ReadStatements.ForText(executor.Dialect, sql, parameters), prepare);
    }

    /// <summary>
    /// Inserts a row. The number of rows is not looked at, SQL Server does not report it with SET NOCOUNT ON.
    /// </summary>
    /// <returns>True.</returns>
    private static async ValueTask<bool> InsertRowAsync<T>(this CommandExecutor executor, T entity)
        where T : class
    {
        await executor.InsertAsync(entity, false).ConfigureAwait(false);

        return true;
    }

    /// <summary>
    /// Runs an UPDATE and finds out if there are rows. They have to be searched if there is nothing to update, or if a driver only reports the
    /// rows whose values are different now.
    /// </summary>
    private static async ValueTask<bool> UpdateOrFindAsync<T>(this CommandExecutor executor, SqlStatement? update, Func<Query<T>> find)
    {
        if (update != null)
        {
            if (await executor.UpdateAsync(update).ConfigureAwait(false) > 0)
            {
                return true;
            }

            if (executor.ReportsFoundRows)
            {
                return false;
            }
        }

        return await executor.ExistsAsync(find()).ConfigureAwait(false);
    }

    private static bool IsNew(EntityModel model, object entity)
    {
        return model.PrimaryKey.Count == 1
               && model.PrimaryKey[0].IsAutoIncrement
               && ValueNormalizer.Normalize(model.PrimaryKey[0].GetValue(entity)) is null or 0 or 0L;
    }

    /// <summary>
    /// Runs the statements in a transaction. A single statement needs none.
    /// </summary>
    private static async ValueTask<int> ExecuteAllAsync(this CommandExecutor executor, IEnumerable<SqlStatement> statements)
    {
        using var remaining = statements.GetEnumerator();

        if (!remaining.MoveNext())
        {
            return 0;
        }

        var first = remaining.Current;

        return remaining.MoveNext()
            ? await executor.RunInTransactionAsync(() => executor.ExecuteAllAsync(first, remaining)).ConfigureAwait(false)
            : await executor.ExecuteAsync(first).ConfigureAwait(false);
    }
}
