// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;

using YAF.Orm.Execution;
using YAF.Orm.Models;
using YAF.Orm.Schemas;

namespace YAF.Orm;

/// <content>
/// Creates, changes and compares tables.
/// </content>
public static partial class ConnectionExtensions
{
    /// <summary>
    /// Creates the table with its indexes, unique constraints and foreign keys.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    public static void CreateTable<T>(this IDbConnection db)
    {
        var executor = CommandExecutor.Sync(db);

        executor.CreateTableAsync(EntityModel.For(typeof(T))).GetResult();
    }

    /// <summary>
    /// Creates the table with its indexes, unique constraints and foreign keys.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The end of the operation.</returns>
    public static async Task CreateTableAsync<T>(this IDbConnection db, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        await executor.CreateTableAsync(EntityModel.For(typeof(T))).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates the table with its indexes, unique constraints and foreign keys if it is not in the database. An existing table is not
    /// compared with the class, see <see cref="GetSchemaDiff{T}"/>.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <returns>True if the table is new.</returns>
    public static bool CreateTableIfNotExists<T>(this IDbConnection db)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.CreateTableIfNotExistsAsync(EntityModel.For(typeof(T))).GetResult();
    }

    /// <summary>
    /// Creates the table with its indexes, unique constraints and foreign keys if it is not in the database. An existing table is not
    /// compared with the class, see <see cref="GetSchemaDiff{T}"/>.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>True if the table is new.</returns>
    public static async Task<bool> CreateTableIfNotExistsAsync<T>(this IDbConnection db, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.CreateTableIfNotExistsAsync(EntityModel.For(typeof(T))).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes the table and its rows if it exists.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <returns>True if it existed.</returns>
    public static bool DropTable<T>(this IDbConnection db)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.DropTableAsync(EntityModel.For(typeof(T))).GetResult();
    }

    /// <summary>
    /// Deletes the table and its rows if it exists.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>True if it existed.</returns>
    public static async Task<bool> DropTableAsync<T>(this IDbConnection db, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.DropTableAsync(EntityModel.For(typeof(T))).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes a table and its rows if it exists.
    /// </summary>
    /// <param name="db">The connection.</param>
    /// <param name="name">The name in the database.</param>
    /// <returns>True if it existed.</returns>
    public static bool DropTable(this IDbConnection db, string name)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.DropTableAsync(name).GetResult();
    }

    /// <summary>
    /// Deletes a table and its rows if it exists.
    /// </summary>
    /// <param name="db">The connection.</param>
    /// <param name="name">The name in the database.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>True if it existed.</returns>
    public static async Task<bool> DropTableAsync(this IDbConnection db, string name, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.DropTableAsync(name).ConfigureAwait(false);
    }

    /// <summary>
    /// Checks if the table is in the database.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <returns>True if it is.</returns>
    public static bool TableExists<T>(this IDbConnection db)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.TableExistsAsync(EntityModel.For(typeof(T))).GetResult();
    }

    /// <summary>
    /// Checks if the table is in the database.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>True if it is.</returns>
    public static async Task<bool> TableExistsAsync<T>(this IDbConnection db, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.TableExistsAsync(EntityModel.For(typeof(T))).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the names of all tables, without views and the tables of the server.
    /// </summary>
    /// <param name="db">The connection.</param>
    /// <returns>The names in the database.</returns>
    public static List<string> GetTableNames(this IDbConnection db)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadTableNamesAsync().GetResult();
    }

    /// <summary>
    /// Gets the names of all tables, without views and the tables of the server.
    /// </summary>
    /// <param name="db">The connection.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The names in the database.</returns>
    public static async Task<List<string>> GetTableNamesAsync(this IDbConnection db, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadTableNamesAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Creates the table again from the class and keeps the rows. Only SQLite needs it, there most parts of a table can't be changed. If
    /// something fails, nothing is changed. Indexes and triggers that are not in the class are kept, and also
    /// checks, collations and the expressions of columns with the attribute Compute. A check with a deleted column is deleted.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="dropColumns">True to delete the columns that are not in the class. Without it, such a column is an error.</param>
    public static void RebuildTable<T>(this IDbConnection db, bool dropColumns = false)
    {
        var executor = CommandExecutor.Sync(db);

        executor.RebuildTableAsync(EntityModel.For(typeof(T)), dropColumns).GetResult();
    }

    /// <summary>
    /// Creates the table again from the class and keeps the rows. Only SQLite needs it, there most parts of a table can't be changed. If
    /// something fails, nothing is changed. Indexes and triggers that are not in the class are kept, and also
    /// checks, collations and the expressions of columns with the attribute Compute. A check with a deleted column is deleted.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="dropColumns">True to delete the columns that are not in the class. Without it, such a column is an error.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The end of the operation.</returns>
    public static async Task RebuildTableAsync<T>(this IDbConnection db, bool dropColumns = false, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        await executor.RebuildTableAsync(EntityModel.For(typeof(T)), dropColumns).ConfigureAwait(false);
    }

    /// <summary>
    /// Compares the table in the database with the class. Another name of a foreign key or a unique constraint is no difference.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="options">The options, or null for the defaults.</param>
    /// <returns>The differences in an order in which they can be changed, none if both are the same.</returns>
    public static List<SchemaChange> GetSchemaDiff<T>(this IDbConnection db, SchemaDiffOptions? options = null)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.CompareAsync([typeof(T)], options).GetResult();
    }

    /// <summary>
    /// Compares the table in the database with the class. Another name of a foreign key or a unique constraint is no difference.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="options">The options, or null for the defaults.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The differences in an order in which they can be changed, none if both are the same.</returns>
    public static async Task<List<SchemaChange>> GetSchemaDiffAsync<T>(
        this IDbConnection db,
        SchemaDiffOptions? options = null,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.CompareAsync([typeof(T)], options).ConfigureAwait(false);
    }

    /// <summary>
    /// Compares tables in the database with their classes. Tables without a class are not reported, and another name of a foreign key or a unique
    /// constraint is no difference.
    /// </summary>
    /// <param name="db">The connection.</param>
    /// <param name="types">The classes.</param>
    /// <param name="options">The options, or null for the defaults.</param>
    /// <returns>The differences table by table, none if both are the same.</returns>
    public static List<SchemaChange> GetSchemaDiff(this IDbConnection db, IEnumerable<Type> types, SchemaDiffOptions? options = null)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.CompareAsync(types, options).GetResult();
    }

    /// <summary>
    /// Compares tables in the database with their classes. Tables without a class are not reported, and another name of a foreign key or a unique
    /// constraint is no difference.
    /// </summary>
    /// <param name="db">The connection.</param>
    /// <param name="types">The classes.</param>
    /// <param name="options">The options, or null for the defaults.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The differences table by table, none if both are the same.</returns>
    public static async Task<List<SchemaChange>> GetSchemaDiffAsync(
        this IDbConnection db,
        IEnumerable<Type> types,
        SchemaDiffOptions? options = null,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.CompareAsync(types, options).ConfigureAwait(false);
    }
}
