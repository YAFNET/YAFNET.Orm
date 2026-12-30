// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

using YAF.Orm.Execution;

namespace YAF.Orm;

/// <content>
/// Writes rows.
/// </content>
public static partial class ConnectionExtensions
{
    /// <summary>
    /// Inserts a row with one statement.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="entity">The entity.</param>
    /// <param name="selectIdentity">True to return the generated key. It has no effect for a table without one. The entity is not
    /// changed.</param>
    /// <returns>The generated key, or the number of rows.</returns>
    /// <remarks>
    /// All columns are written, except those the database generates or computes. A property that is null is NULL in the row, also if the column has a
    /// default: the database uses the default only for a column that is missing in the statement.
    /// </remarks>
    public static long Insert<T>(this IDbConnection db, T entity, bool selectIdentity = false)
        where T : class
    {
        var executor = CommandExecutor.Sync(db);

        return executor.InsertAsync(entity, selectIdentity).GetResult();
    }

    /// <summary>
    /// Inserts a row with one statement.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="entity">The entity.</param>
    /// <param name="selectIdentity">True to return the generated key. It has no effect for a table without one. The entity is not
    /// changed.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The generated key, or the number of rows.</returns>
    /// <remarks>
    /// All columns are written, except those the database generates or computes. A property that is null is NULL in the row, also if the column has a
    /// default: the database uses the default only for a column that is missing in the statement.
    /// </remarks>
    public static async Task<long> InsertAsync<T>(
        this IDbConnection db,
        T entity,
        bool selectIdentity = false,
        CancellationToken token = default)
        where T : class
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.InsertAsync(entity, selectIdentity).ConfigureAwait(false);
    }

    /// <summary>
    /// Inserts rows with a statement for each of them, in one transaction. An open transaction of the connection is used.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="entities">The entities.</param>
    /// <returns>The number of rows.</returns>
    /// <remarks>
    /// All columns are written, except those the database generates or computes. A property that is null is NULL in the row, also if the column has a
    /// default: the database uses the default only for a column that is missing in the statement.
    /// </remarks>
    public static int InsertAll<T>(this IDbConnection db, IEnumerable<T> entities)
        where T : class
    {
        var executor = CommandExecutor.Sync(db);

        return executor.InsertAllAsync(entities).GetResult();
    }

    /// <summary>
    /// Inserts rows with a statement for each of them, in one transaction. An open transaction of the connection is used.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="entities">The entities.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The number of rows.</returns>
    /// <remarks>
    /// All columns are written, except those the database generates or computes. A property that is null is NULL in the row, also if the column has a
    /// default: the database uses the default only for a column that is missing in the statement.
    /// </remarks>
    public static async Task<int> InsertAllAsync<T>(this IDbConnection db, IEnumerable<T> entities, CancellationToken token = default)
        where T : class
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.InsertAllAsync(entities).ConfigureAwait(false);
    }

    /// <summary>
    /// Inserts rows with as few statements as the database allows. Several statements run in one transaction, an open one of the
    /// connection is used.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="entities">The entities.</param>
    /// <returns>The number of rows.</returns>
    /// <remarks>
    /// All columns are written, except those the database generates or computes. A property that is null is NULL in the row, also if the column has a
    /// default: the database uses the default only for a column that is missing in the statement.
    /// </remarks>
    public static int BulkInsert<T>(this IDbConnection db, IEnumerable<T> entities)
        where T : class
    {
        var executor = CommandExecutor.Sync(db);

        return executor.BulkInsertAsync(entities).GetResult();
    }

    /// <summary>
    /// Inserts rows with as few statements as the database allows. Several statements run in one transaction, an open one of the
    /// connection is used.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="entities">The entities.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The number of rows.</returns>
    /// <remarks>
    /// All columns are written, except those the database generates or computes. A property that is null is NULL in the row, also if the column has a
    /// default: the database uses the default only for a column that is missing in the statement.
    /// </remarks>
    public static async Task<int> BulkInsertAsync<T>(this IDbConnection db, IEnumerable<T> entities, CancellationToken token = default)
        where T : class
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.BulkInsertAsync(entities).ConfigureAwait(false);
    }

    /// <summary>
    /// Inserts many rows in the way the driver has for it: SqlBulkCopy, COPY of PostgreSQL, or LOAD DATA of MySQL. SQLite has none, there it is
    /// the same as BulkInsert. All rows are inserted or none; an open transaction of the connection is used, and after an error the
    /// application has to roll it back.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="entities">The entities. They are read one after the other while the rows are written.</param>
    /// <returns>The number of rows.</returns>
    /// <remarks>
    /// The columns are those of BulkInsert, and triggers and constraints work like for an INSERT. The user also needs the right to read the
    /// table. <see cref="Database.BeforeExecute"/> and <see cref="Database.AfterExecute"/> are not called, except on SQLite.
    /// </remarks>
    /// <exception cref="NotSupportedException">MySQL and MariaDB need AllowLoadLocalInfile=true in the connection string and local_infile=ON on
    /// the server.</exception>
    public static int BulkCopy<T>(this IDbConnection db, IEnumerable<T> entities)
        where T : class
    {
        var executor = CommandExecutor.Sync(db);

        return executor.BulkCopyAsync(entities).GetResult();
    }

    /// <summary>
    /// Inserts many rows in the way the driver has for it: SqlBulkCopy, COPY of PostgreSQL, or LOAD DATA of MySQL. SQLite has none, there it is
    /// the same as BulkInsert. All rows are inserted or none; an open transaction of the connection is used, and after an error the
    /// application has to roll it back.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="entities">The entities. They are read one after the other while the rows are written.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The number of rows.</returns>
    /// <remarks>
    /// The columns are those of BulkInsert, and triggers and constraints work like for an INSERT. The user also needs the right to read the
    /// table. <see cref="Database.BeforeExecute"/> and <see cref="Database.AfterExecute"/> are not called, except on SQLite.
    /// </remarks>
    /// <exception cref="NotSupportedException">MySQL and MariaDB need AllowLoadLocalInfile=true in the connection string and local_infile=ON on
    /// the server.</exception>
    public static async Task<int> BulkCopyAsync<T>(this IDbConnection db, IEnumerable<T> entities, CancellationToken token = default)
        where T : class
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.BulkCopyAsync(entities).ConfigureAwait(false);
    }

    /// <summary>
    /// Updates all columns of the row with the key of the entity.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="entity">The entity.</param>
    /// <returns>The number of rows, 0 if all columns belong to the key.</returns>
    public static int Update<T>(this IDbConnection db, T entity)
        where T : class
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ExecuteOptionalAsync(new StatementBuilder(executor.Dialect).Update(entity)).GetResult();
    }

    /// <summary>
    /// Updates all columns of the row with the key of the entity.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="entity">The entity.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The number of rows, 0 if all columns belong to the key.</returns>
    public static async Task<int> UpdateAsync<T>(this IDbConnection db, T entity, CancellationToken token = default)
        where T : class
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ExecuteOptionalAsync(new StatementBuilder(executor.Dialect).Update(entity)).ConfigureAwait(false);
    }

    /// <summary>
    /// Updates all columns except the key in the rows of a condition.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="entity">The entity.</param>
    /// <param name="where">The condition, or null for all rows.</param>
    /// <returns>The number of rows, 0 if all columns belong to the key.</returns>
    public static int Update<T>(this IDbConnection db, T entity, Expression<Func<T, bool>>? where)
        where T : class
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ExecuteOptionalAsync(new StatementBuilder(executor.Dialect).Update(entity, where)).GetResult();
    }

    /// <summary>
    /// Updates all columns except the key in the rows of a condition.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="entity">The entity.</param>
    /// <param name="where">The condition, or null for all rows.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The number of rows, 0 if all columns belong to the key.</returns>
    public static async Task<int> UpdateAsync<T>(
        this IDbConnection db,
        T entity,
        Expression<Func<T, bool>>? where,
        CancellationToken token = default)
        where T : class
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ExecuteOptionalAsync(new StatementBuilder(executor.Dialect).Update(entity, where)).ConfigureAwait(false);
    }

    /// <summary>
    /// Updates the named columns.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="values">The new values, for example () => new User { Name = name }. A property that is set to null or 0 is updated
    /// too.</param>
    /// <param name="where">The condition, or null for all rows.</param>
    /// <param name="prepare">An action that can change the command before it runs, or null.</param>
    /// <returns>The number of rows.</returns>
    public static int UpdateOnly<T>(
        this IDbConnection db,
        Expression<Func<T>> values,
        Expression<Func<T, bool>>? where = null,
        Action<DbCommand>? prepare = null)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ExecuteAsync(new StatementBuilder(executor.Dialect).UpdateOnly(values, where), prepare).GetResult();
    }

    /// <summary>
    /// Updates the named columns.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="values">The new values, for example () => new User { Name = name }. A property that is set to null or 0 is updated
    /// too.</param>
    /// <param name="where">The condition, or null for all rows.</param>
    /// <param name="prepare">An action that can change the command before it runs, or null.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The number of rows.</returns>
    public static async Task<int> UpdateOnlyAsync<T>(
        this IDbConnection db,
        Expression<Func<T>> values,
        Expression<Func<T, bool>>? where = null,
        Action<DbCommand>? prepare = null,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ExecuteAsync(new StatementBuilder(executor.Dialect).UpdateOnly(values, where), prepare).ConfigureAwait(false);
    }

    /// <summary>
    /// Adds numbers to the named columns. A column that is NULL stays NULL.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="values">The numbers to add, for example () => new Topic { Views = 1 }.</param>
    /// <param name="where">The condition, or null for all rows.</param>
    /// <param name="prepare">An action that can change the command before it runs, or null.</param>
    /// <returns>The number of rows.</returns>
    public static int UpdateAdd<T>(
        this IDbConnection db,
        Expression<Func<T>> values,
        Expression<Func<T, bool>>? where = null,
        Action<DbCommand>? prepare = null)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ExecuteAsync(new StatementBuilder(executor.Dialect).UpdateAdd(values, where), prepare).GetResult();
    }

    /// <summary>
    /// Adds numbers to the named columns. A column that is NULL stays NULL.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="values">The numbers to add, for example () => new Topic { Views = 1 }.</param>
    /// <param name="where">The condition, or null for all rows.</param>
    /// <param name="prepare">An action that can change the command before it runs, or null.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The number of rows.</returns>
    public static async Task<int> UpdateAddAsync<T>(
        this IDbConnection db,
        Expression<Func<T>> values,
        Expression<Func<T, bool>>? where = null,
        Action<DbCommand>? prepare = null,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ExecuteAsync(new StatementBuilder(executor.Dialect).UpdateAdd(values, where), prepare).ConfigureAwait(false);
    }

    /// <summary>
    /// Updates the row with the key of the entity, or inserts it if there is none. If the key is generated by the database and is still
    /// 0, the row is inserted at once; a new row always gets a generated key.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="entity">The entity.</param>
    /// <returns>True if a row was inserted, false if one was updated.</returns>
    public static bool Upsert<T>(this IDbConnection db, T entity)
        where T : class
    {
        var executor = CommandExecutor.Sync(db);

        return executor.UpsertAsync(entity).GetResult();
    }

    /// <summary>
    /// Updates the row with the key of the entity, or inserts it if there is none. If the key is generated by the database and is still
    /// 0, the row is inserted at once; a new row always gets a generated key.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="entity">The entity.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>True if a row was inserted, false if one was updated.</returns>
    public static async Task<bool> UpsertAsync<T>(this IDbConnection db, T entity, CancellationToken token = default)
        where T : class
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.UpsertAsync(entity).ConfigureAwait(false);
    }

    /// <summary>
    /// Updates all columns except the key in the rows of a condition, or inserts the entity if there are none.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="entity">The entity.</param>
    /// <param name="where">The condition.</param>
    /// <returns>True if a row was inserted, false if rows were updated.</returns>
    public static bool Upsert<T>(this IDbConnection db, T entity, Expression<Func<T, bool>> where)
        where T : class
    {
        var executor = CommandExecutor.Sync(db);

        return executor.UpsertAsync(entity, where).GetResult();
    }

    /// <summary>
    /// Updates all columns except the key in the rows of a condition, or inserts the entity if there are none.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="entity">The entity.</param>
    /// <param name="where">The condition.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>True if a row was inserted, false if rows were updated.</returns>
    public static async Task<bool> UpsertAsync<T>(
        this IDbConnection db,
        T entity,
        Expression<Func<T, bool>> where,
        CancellationToken token = default)
        where T : class
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.UpsertAsync(entity, where).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes the rows of a condition.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="where">The condition, or null for all rows.</param>
    /// <returns>The number of rows.</returns>
    public static int Delete<T>(this IDbConnection db, Expression<Func<T, bool>>? where)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ExecuteAsync(new StatementBuilder(executor.Dialect).Delete(where)).GetResult();
    }

    /// <summary>
    /// Deletes the rows of a condition.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="where">The condition, or null for all rows.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The number of rows.</returns>
    public static async Task<int> DeleteAsync<T>(this IDbConnection db, Expression<Func<T, bool>>? where, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ExecuteAsync(new StatementBuilder(executor.Dialect).Delete(where)).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes the rows of a query. The query can have conditions, comments and an alias, and nothing else.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query, for example db.From&lt;User&gt;().Where(x =&gt; x.BoardID == 5). It is not changed.</param>
    /// <returns>The number of rows.</returns>
    /// <exception cref="NotSupportedException">
    /// The query has another part, for example a join or an order, or it has no condition. <see cref="DeleteAll{T}"/> deletes all rows.
    /// </exception>
    public static int Delete<T>(this IDbConnection db, Query<T> query)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ExecuteAsync(new StatementBuilder(executor.Dialect).DeleteByQuery(query)).GetResult();
    }

    /// <summary>
    /// Deletes the rows of a query. The query can have conditions, comments and an alias, and nothing else.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="query">The query, for example db.From&lt;User&gt;().Where(x =&gt; x.BoardID == 5). It is not changed.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The number of rows.</returns>
    /// <exception cref="NotSupportedException">
    /// The query has another part, for example a join or an order, or it has no condition. <see cref="DeleteAllAsync{T}"/> deletes all rows.
    /// </exception>
    public static async Task<int> DeleteAsync<T>(this IDbConnection db, Query<T> query, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ExecuteAsync(new StatementBuilder(executor.Dialect).DeleteByQuery(query)).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes the row with the key of the entity.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="entity">The entity.</param>
    /// <returns>The number of rows.</returns>
    public static int Delete<T>(this IDbConnection db, T entity)
        where T : class
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ExecuteAsync(new StatementBuilder(executor.Dialect).DeleteEntity(entity)).GetResult();
    }

    /// <summary>
    /// Deletes the row with the key of the entity.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="entity">The entity.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The number of rows.</returns>
    public static async Task<int> DeleteAsync<T>(this IDbConnection db, T entity, CancellationToken token = default)
        where T : class
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ExecuteAsync(new StatementBuilder(executor.Dialect).DeleteEntity(entity)).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes the row with a key.
    /// </summary>
    /// <typeparam name="T">The class of the table. It must have a key with one column.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="id">The key.</param>
    /// <returns>The number of rows.</returns>
    public static int DeleteById<T>(this IDbConnection db, object id)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ExecuteAsync(new StatementBuilder(executor.Dialect).DeleteById<T>(id)).GetResult();
    }

    /// <summary>
    /// Deletes the row with a key.
    /// </summary>
    /// <typeparam name="T">The class of the table. It must have a key with one column.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="id">The key.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The number of rows.</returns>
    public static async Task<int> DeleteByIdAsync<T>(this IDbConnection db, object id, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ExecuteAsync(new StatementBuilder(executor.Dialect).DeleteById<T>(id)).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes the rows with the given keys.
    /// </summary>
    /// <typeparam name="T">The class of the table. It must have a key with one column.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="ids">The keys. Without a key no row is deleted.</param>
    /// <returns>The number of rows.</returns>
    public static int DeleteByIds<T>(this IDbConnection db, IEnumerable ids)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ExecuteAsync(new StatementBuilder(executor.Dialect).DeleteByIds<T>(ids)).GetResult();
    }

    /// <summary>
    /// Deletes the rows with the given keys.
    /// </summary>
    /// <typeparam name="T">The class of the table. It must have a key with one column.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="ids">The keys. Without a key no row is deleted.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The number of rows.</returns>
    public static async Task<int> DeleteByIdsAsync<T>(this IDbConnection db, IEnumerable ids, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ExecuteAsync(new StatementBuilder(executor.Dialect).DeleteByIds<T>(ids)).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes all rows of a table.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <returns>The number of rows.</returns>
    public static int DeleteAll<T>(this IDbConnection db)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ExecuteAsync(new StatementBuilder(executor.Dialect).DeleteAll<T>()).GetResult();
    }

    /// <summary>
    /// Deletes all rows of a table.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The number of rows.</returns>
    public static async Task<int> DeleteAllAsync<T>(this IDbConnection db, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ExecuteAsync(new StatementBuilder(executor.Dialect).DeleteAll<T>()).ConfigureAwait(false);
    }

    /// <summary>
    /// Runs a SQL text.
    /// </summary>
    /// <param name="db">The connection.</param>
    /// <param name="sql">The SQL. A value is written as @name.</param>
    /// <param name="parameters">The values: an object with a property for each name, or a dictionary.</param>
    /// <returns>The number of rows as the driver reports it, 0 if the statement changes none.</returns>
    public static int Execute(this IDbConnection db, string sql, object? parameters = null)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ExecuteTextAsync(sql, parameters).GetResult();
    }

    /// <summary>
    /// Runs a SQL text.
    /// </summary>
    /// <param name="db">The connection.</param>
    /// <param name="sql">The SQL. A value is written as @name.</param>
    /// <param name="parameters">The values: an object with a property for each name, or a dictionary.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The number of rows as the driver reports it, 0 if the statement changes none.</returns>
    public static async Task<int> ExecuteAsync(
        this IDbConnection db,
        string sql,
        object? parameters = null,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ExecuteTextAsync(sql, parameters).ConfigureAwait(false);
    }
}
