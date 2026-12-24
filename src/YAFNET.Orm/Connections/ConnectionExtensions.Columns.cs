// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Data;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

using YAF.Orm.Execution;
using YAF.Orm.Expressions;
using YAF.Orm.Models;
using YAF.Orm.Schemas;

namespace YAF.Orm;

/// <content>
/// Adds, changes and describes columns.
/// </content>
public static partial class ConnectionExtensions
{
    /// <summary>
    /// Checks if a column is in the database.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="property">The property, for example x => x.Name.</param>
    /// <returns>True if it is; false also if there is no such table.</returns>
    public static bool ColumnExists<T>(this IDbConnection db, Expression<Func<T, object?>> property)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ColumnExistsAsync(EntityModel.For(typeof(T)), executor.GetColumnName(property)).GetResult();
    }

    /// <summary>
    /// Checks if a column is in the database.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="property">The property, for example x => x.Name.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>True if it is; false also if there is no such table.</returns>
    public static async Task<bool> ColumnExistsAsync<T>(
        this IDbConnection db,
        Expression<Func<T, object?>> property,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ColumnExistsAsync(EntityModel.For(typeof(T)), executor.GetColumnName(property)).ConfigureAwait(false);
    }

    /// <summary>
    /// Checks if a column is in the database.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="name">The name of the column in the database.</param>
    /// <returns>True if it is; false also if there is no such table.</returns>
    public static bool ColumnExists<T>(this IDbConnection db, string name)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ColumnExistsAsync(EntityModel.For(typeof(T)), name).GetResult();
    }

    /// <summary>
    /// Checks if a column is in the database.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="name">The name of the column in the database.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>True if it is; false also if there is no such table.</returns>
    public static async Task<bool> ColumnExistsAsync<T>(this IDbConnection db, string name, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ColumnExistsAsync(EntityModel.For(typeof(T)), name).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the columns of the table or view.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <returns>The columns in their order, none if there is no such table.</returns>
    public static List<ColumnInfo> GetColumns<T>(this IDbConnection db)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadColumnsAsync(EntityModel.For(typeof(T))).GetResult();
    }

    /// <summary>
    /// Gets the columns of the table or view.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The columns in their order, none if there is no such table.</returns>
    public static async Task<List<ColumnInfo>> GetColumnsAsync<T>(this IDbConnection db, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadColumnsAsync(EntityModel.For(typeof(T))).ConfigureAwait(false);
    }

    /// <summary>
    /// Adds a column with its default. An index and a foreign key are added with <see cref="CreateMissingIndexes{T}"/> and AddForeignKey; in
    /// SQLite the foreign key comes with the column.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="property">The property, for example x => x.Name.</param>
    public static void AddColumn<T>(this IDbConnection db, Expression<Func<T, object?>> property)
    {
        var executor = CommandExecutor.Sync(db);

        executor.AddColumnAsync(EntityModel.For(typeof(T)), PropertyExpression.FindColumn(property)).GetResult();
    }

    /// <summary>
    /// Adds a column with its default. An index and a foreign key are added with <see cref="CreateMissingIndexes{T}"/> and AddForeignKey; in
    /// SQLite the foreign key comes with the column.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="property">The property, for example x => x.Name.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The end of the operation.</returns>
    public static async Task AddColumnAsync<T>(
        this IDbConnection db,
        Expression<Func<T, object?>> property,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        await executor.AddColumnAsync(EntityModel.For(typeof(T)), PropertyExpression.FindColumn(property)).ConfigureAwait(false);
    }

    /// <summary>
    /// Changes the type, the collation and NULL of a column to those of the property. The default stays as it is.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="property">The property, for example x => x.Name.</param>
    public static void AlterColumn<T>(this IDbConnection db, Expression<Func<T, object?>> property)
    {
        var executor = CommandExecutor.Sync(db);

        executor.AlterColumnAsync(EntityModel.For(typeof(T)), PropertyExpression.FindColumn(property), null).GetResult();
    }

    /// <summary>
    /// Changes the type, the collation and NULL of a column to those of the property. The default stays as it is.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="property">The property, for example x => x.Name.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The end of the operation.</returns>
    public static async Task AlterColumnAsync<T>(
        this IDbConnection db,
        Expression<Func<T, object?>> property,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        await executor.AlterColumnAsync(EntityModel.For(typeof(T)), PropertyExpression.FindColumn(property), null).ConfigureAwait(false);
    }

    /// <summary>
    /// Renames a column to the one of the property and changes its type, collation and NULL. The default stays as it is.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="property">The property, for example x => x.Name.</param>
    /// <param name="oldName">The name the column has in the database now.</param>
    public static void AlterColumn<T>(this IDbConnection db, Expression<Func<T, object?>> property, string oldName)
    {
        var executor = CommandExecutor.Sync(db);

        executor.AlterColumnAsync(EntityModel.For(typeof(T)), PropertyExpression.FindColumn(property), oldName).GetResult();
    }

    /// <summary>
    /// Renames a column to the one of the property and changes its type, collation and NULL. The default stays as it is.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="property">The property, for example x => x.Name.</param>
    /// <param name="oldName">The name the column has in the database now.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The end of the operation.</returns>
    public static async Task AlterColumnAsync<T>(
        this IDbConnection db,
        Expression<Func<T, object?>> property,
        string oldName,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        await executor.AlterColumnAsync(EntityModel.For(typeof(T)), PropertyExpression.FindColumn(property), oldName).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes a column and its values. It has to exist.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="property">The property, for example x => x.Name.</param>
    public static void DropColumn<T>(this IDbConnection db, Expression<Func<T, object?>> property)
    {
        var executor = CommandExecutor.Sync(db);

        executor.DropColumnAsync(EntityModel.For(typeof(T)), executor.GetColumnName(property)).GetResult();
    }

    /// <summary>
    /// Deletes a column and its values. It has to exist.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="property">The property, for example x => x.Name.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The end of the operation.</returns>
    public static async Task DropColumnAsync<T>(
        this IDbConnection db,
        Expression<Func<T, object?>> property,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        await executor.DropColumnAsync(EntityModel.For(typeof(T)), executor.GetColumnName(property)).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes a column and its values. It has to exist.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="name">The name of the column in the database.</param>
    public static void DropColumn<T>(this IDbConnection db, string name)
    {
        var executor = CommandExecutor.Sync(db);

        executor.DropColumnAsync(EntityModel.For(typeof(T)), name).GetResult();
    }

    /// <summary>
    /// Deletes a column and its values. It has to exist.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="name">The name of the column in the database.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The end of the operation.</returns>
    public static async Task DropColumnAsync<T>(this IDbConnection db, string name, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        await executor.DropColumnAsync(EntityModel.For(typeof(T)), name).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the type of a column as the database reports it, without the length; in SQLite as it was declared.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="property">The property, for example x => x.Name.</param>
    /// <returns>The type.</returns>
    public static string ColumnDataType<T>(this IDbConnection db, Expression<Func<T, object?>> property)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadDataTypeAsync(EntityModel.For(typeof(T)), executor.GetColumnName(property)).GetResult();
    }

    /// <summary>
    /// Gets the type of a column as the database reports it, without the length; in SQLite as it was declared.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="property">The property, for example x => x.Name.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The type.</returns>
    public static async Task<string> ColumnDataTypeAsync<T>(
        this IDbConnection db,
        Expression<Func<T, object?>> property,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadDataTypeAsync(EntityModel.For(typeof(T)), executor.GetColumnName(property)).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the type of a column as the database reports it, without the length; in SQLite as it was declared.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="name">The name of the column in the database.</param>
    /// <returns>The type.</returns>
    public static string ColumnDataType<T>(this IDbConnection db, string name)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadDataTypeAsync(EntityModel.For(typeof(T)), name).GetResult();
    }

    /// <summary>
    /// Gets the type of a column as the database reports it, without the length; in SQLite as it was declared.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="name">The name of the column in the database.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The type.</returns>
    public static async Task<string> ColumnDataTypeAsync<T>(this IDbConnection db, string name, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadDataTypeAsync(EntityModel.For(typeof(T)), name).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the largest number of characters of a column.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="property">The property, for example x => x.Name.</param>
    /// <returns>The number, or null if there is no limit or the column is no text.</returns>
    public static int? ColumnMaxLength<T>(this IDbConnection db, Expression<Func<T, object?>> property)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadMaxLengthAsync(EntityModel.For(typeof(T)), executor.GetColumnName(property)).GetResult();
    }

    /// <summary>
    /// Gets the largest number of characters of a column.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="property">The property, for example x => x.Name.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The number, or null if there is no limit or the column is no text.</returns>
    public static async Task<int?> ColumnMaxLengthAsync<T>(
        this IDbConnection db,
        Expression<Func<T, object?>> property,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadMaxLengthAsync(EntityModel.For(typeof(T)), executor.GetColumnName(property)).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the largest number of characters of a column.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="name">The name of the column in the database.</param>
    /// <returns>The number, or null if there is no limit or the column is no text.</returns>
    public static int? ColumnMaxLength<T>(this IDbConnection db, string name)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadMaxLengthAsync(EntityModel.For(typeof(T)), name).GetResult();
    }

    /// <summary>
    /// Gets the largest number of characters of a column.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="name">The name of the column in the database.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The number, or null if there is no limit or the column is no text.</returns>
    public static async Task<int?> ColumnMaxLengthAsync<T>(this IDbConnection db, string name, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadMaxLengthAsync(EntityModel.For(typeof(T)), name).ConfigureAwait(false);
    }

    /// <summary>
    /// Checks if a column can be NULL.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="property">The property, for example x => x.Name.</param>
    /// <returns>True if it can.</returns>
    public static bool ColumnIsNullable<T>(this IDbConnection db, Expression<Func<T, object?>> property)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadIsNullableAsync(EntityModel.For(typeof(T)), executor.GetColumnName(property)).GetResult();
    }

    /// <summary>
    /// Checks if a column can be NULL.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="property">The property, for example x => x.Name.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>True if it can.</returns>
    public static async Task<bool> ColumnIsNullableAsync<T>(
        this IDbConnection db,
        Expression<Func<T, object?>> property,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadIsNullableAsync(EntityModel.For(typeof(T)), executor.GetColumnName(property)).ConfigureAwait(false);
    }

    /// <summary>
    /// Checks if a column can be NULL.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="name">The name of the column in the database.</param>
    /// <returns>True if it can.</returns>
    public static bool ColumnIsNullable<T>(this IDbConnection db, string name)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadIsNullableAsync(EntityModel.For(typeof(T)), name).GetResult();
    }

    /// <summary>
    /// Checks if a column can be NULL.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="name">The name of the column in the database.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>True if it can.</returns>
    public static async Task<bool> ColumnIsNullableAsync<T>(this IDbConnection db, string name, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadIsNullableAsync(EntityModel.For(typeof(T)), name).ConfigureAwait(false);
    }
}
