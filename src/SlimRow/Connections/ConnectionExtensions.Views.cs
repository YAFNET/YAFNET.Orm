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
using SlimRow.Expressions;
using SlimRow.Models;
using SlimRow.Schemas;

namespace SlimRow;

/// <content>
/// Creates and deletes views and functions.
/// </content>
public static partial class ConnectionExtensions
{
    /// <summary>
    /// Creates a view.
    /// </summary>
    /// <typeparam name="T">The class of the view.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="select">The SELECT.</param>
    /// <param name="isIndexed">True if the view gets an index later. SQL Server then binds it to its tables, and their names need the schema
    /// in the SELECT.</param>
    public static void CreateView<T>(this IDbConnection db, string select, bool isIndexed = false)
    {
        var executor = CommandExecutor.Sync(db);

        executor.CreateViewAsync(EntityModel.For(typeof(T)), select, isIndexed).GetResult();
    }

    /// <summary>
    /// Creates a view.
    /// </summary>
    /// <typeparam name="T">The class of the view.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="select">The SELECT.</param>
    /// <param name="isIndexed">True if the view gets an index later. SQL Server then binds it to its tables, and their names need the schema
    /// in the SELECT.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The end of the operation.</returns>
    public static async Task CreateViewAsync<T>(
        this IDbConnection db,
        string select,
        bool isIndexed = false,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        await executor.CreateViewAsync(EntityModel.For(typeof(T)), select, isIndexed).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a view.
    /// </summary>
    /// <typeparam name="T">The class of the view.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="select">The query. Its values are written into the SQL.</param>
    /// <param name="isIndexed">True if the view gets an index later. SQL Server then binds it to its tables, the naming strategy has to give
    /// them a schema.</param>
    public static void CreateView<T>(this IDbConnection db, Query select, bool isIndexed = false)
    {
        var executor = CommandExecutor.Sync(db);

        executor.CreateViewAsync(EntityModel.For(typeof(T)), Guard.NotNull(select, nameof(select)).ToInlineSql(), isIndexed).GetResult();
    }

    /// <summary>
    /// Creates a view.
    /// </summary>
    /// <typeparam name="T">The class of the view.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="select">The query. Its values are written into the SQL.</param>
    /// <param name="isIndexed">True if the view gets an index later. SQL Server then binds it to its tables, the naming strategy has to give
    /// them a schema.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The end of the operation.</returns>
    public static async Task CreateViewAsync<T>(
        this IDbConnection db,
        Query select,
        bool isIndexed = false,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        await executor.CreateViewAsync(EntityModel.For(typeof(T)), Guard.NotNull(select, nameof(select)).ToInlineSql(), isIndexed).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes the view if it exists.
    /// </summary>
    /// <typeparam name="T">The class of the view.</typeparam>
    /// <param name="db">The connection.</param>
    /// <returns>True if it existed.</returns>
    public static bool DropView<T>(this IDbConnection db)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.DropViewAsync(EntityModel.For(typeof(T))).GetResult();
    }

    /// <summary>
    /// Deletes the view if it exists.
    /// </summary>
    /// <typeparam name="T">The class of the view.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>True if it existed.</returns>
    public static async Task<bool> DropViewAsync<T>(this IDbConnection db, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.DropViewAsync(EntityModel.For(typeof(T))).ConfigureAwait(false);
    }

    /// <summary>
    /// Checks if the view is in the database.
    /// </summary>
    /// <typeparam name="T">The class of the view.</typeparam>
    /// <param name="db">The connection.</param>
    /// <returns>True if it is.</returns>
    public static bool ViewExists<T>(this IDbConnection db)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ViewExistsAsync(EntityModel.For(typeof(T))).GetResult();
    }

    /// <summary>
    /// Checks if the view is in the database.
    /// </summary>
    /// <typeparam name="T">The class of the view.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>True if it is.</returns>
    public static async Task<bool> ViewExistsAsync<T>(this IDbConnection db, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ViewExistsAsync(EntityModel.For(typeof(T))).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates the unique clustered index of a view, which stores its rows. Only SQL Server has this, the others throw a <see
    /// cref="NotSupportedException"/>.
    /// </summary>
    /// <typeparam name="T">The class of the view.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="name">The part of the name after the view: UserForum_PK for {view}_UserForum_PK.</param>
    /// <param name="properties">A property, or several in the order of the key: x => new { x.A, x.B }.</param>
    public static void CreateViewIndex<T>(this IDbConnection db, string name, Expression<Func<T, object?>> properties)
    {
        var executor = CommandExecutor.Sync(db);

        executor.CreateViewIndexAsync(EntityModel.For(typeof(T)), name, PropertyExpression.FindColumns(properties)).GetResult();
    }

    /// <summary>
    /// Creates the unique clustered index of a view, which stores its rows. Only SQL Server has this, the others throw a <see
    /// cref="NotSupportedException"/>.
    /// </summary>
    /// <typeparam name="T">The class of the view.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="name">The part of the name after the view: UserForum_PK for {view}_UserForum_PK.</param>
    /// <param name="properties">A property, or several in the order of the key: x => new { x.A, x.B }.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The end of the operation.</returns>
    public static async Task CreateViewIndexAsync<T>(
        this IDbConnection db,
        string name,
        Expression<Func<T, object?>> properties,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        await executor.CreateViewIndexAsync(EntityModel.For(typeof(T)), name, PropertyExpression.FindColumns(properties)).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes the index of a view if it exists.
    /// </summary>
    /// <typeparam name="T">The class of the view.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="name">The part of the name after the view: UserForum_PK for {view}_UserForum_PK.</param>
    /// <returns>True if it existed.</returns>
    public static bool DropViewIndex<T>(this IDbConnection db, string name)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.DropViewIndexAsync(EntityModel.For(typeof(T)), name).GetResult();
    }

    /// <summary>
    /// Deletes the index of a view if it exists.
    /// </summary>
    /// <typeparam name="T">The class of the view.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="name">The part of the name after the view: UserForum_PK for {view}_UserForum_PK.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>True if it existed.</returns>
    public static async Task<bool> DropViewIndexAsync<T>(this IDbConnection db, string name, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.DropViewIndexAsync(EntityModel.For(typeof(T)), name).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes a function if it exists. In PostgreSQL all functions with the name are deleted, whatever their parameters are.
    /// </summary>
    /// <param name="db">The connection.</param>
    /// <param name="name">The name in the database.</param>
    /// <returns>True if it existed.</returns>
    public static bool DropFunction(this IDbConnection db, string name)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.DropFunctionAsync(name).GetResult();
    }

    /// <summary>
    /// Deletes a function if it exists. In PostgreSQL all functions with the name are deleted, whatever their parameters are.
    /// </summary>
    /// <param name="db">The connection.</param>
    /// <param name="name">The name in the database.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>True if it existed.</returns>
    public static async Task<bool> DropFunctionAsync(this IDbConnection db, string name, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.DropFunctionAsync(name).ConfigureAwait(false);
    }
}
