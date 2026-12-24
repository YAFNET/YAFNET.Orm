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
/// Adds, deletes and describes keys, constraints and indexes.
/// </content>
public static partial class ConnectionExtensions
{
    /// <summary>
    /// Adds the foreign key of a property, as its attribute describes it.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="property">The property with the attribute References or ForeignKey.</param>
    public static void AddForeignKey<T>(this IDbConnection db, Expression<Func<T, object?>> property)
    {
        var executor = CommandExecutor.Sync(db);

        executor.AddForeignKeyAsync(EntityModel.For(typeof(T)), executor.GetForeignKey(EntityModel.For(typeof(T)), property)).GetResult();
    }

    /// <summary>
    /// Adds the foreign key of a property, as its attribute describes it.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="property">The property with the attribute References or ForeignKey.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The end of the operation.</returns>
    public static async Task AddForeignKeyAsync<T>(
        this IDbConnection db,
        Expression<Func<T, object?>> property,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        await executor.AddForeignKeyAsync(EntityModel.For(typeof(T)), executor.GetForeignKey(EntityModel.For(typeof(T)), property)).ConfigureAwait(false);
    }

    /// <summary>
    /// Adds a foreign key.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <typeparam name="TReferenced">The class of the referenced table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="property">The property of the column.</param>
    /// <param name="referencedProperty">The property of the referenced column.</param>
    /// <param name="onDelete">The rule for deleted rows: CASCADE, SET NULL, SET DEFAULT or NO ACTION. With null they can't be
    /// deleted.</param>
    /// <param name="name">The name, or null for the usual one: FK_{table}_{referenced table}_{column}.</param>
    public static void AddForeignKey<T, TReferenced>(
        this IDbConnection db,
        Expression<Func<T, object?>> property,
        Expression<Func<TReferenced, object?>> referencedProperty,
        string? onDelete = null,
        string? name = null)
    {
        var executor = CommandExecutor.Sync(db);

        executor.AddForeignKeyAsync(EntityModel.For(typeof(T)), executor.GetForeignKey(EntityModel.For(typeof(T)), property, referencedProperty, onDelete, name)).GetResult();
    }

    /// <summary>
    /// Adds a foreign key.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <typeparam name="TReferenced">The class of the referenced table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="property">The property of the column.</param>
    /// <param name="referencedProperty">The property of the referenced column.</param>
    /// <param name="onDelete">The rule for deleted rows: CASCADE, SET NULL, SET DEFAULT or NO ACTION. With null they can't be
    /// deleted.</param>
    /// <param name="name">The name, or null for the usual one: FK_{table}_{referenced table}_{column}.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The end of the operation.</returns>
    public static async Task AddForeignKeyAsync<T, TReferenced>(
        this IDbConnection db,
        Expression<Func<T, object?>> property,
        Expression<Func<TReferenced, object?>> referencedProperty,
        string? onDelete = null,
        string? name = null,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        await executor.AddForeignKeyAsync(EntityModel.For(typeof(T)), executor.GetForeignKey(EntityModel.For(typeof(T)), property, referencedProperty, onDelete, name)).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes a foreign key if it exists, in MySQL together with the index the server created for it.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="name">The name of the key.</param>
    /// <returns>True if it existed.</returns>
    public static bool DropForeignKey<T>(this IDbConnection db, string name)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.DropConstraintAsync(EntityModel.For(typeof(T)), name, ConstraintKind.ForeignKey).GetResult();
    }

    /// <summary>
    /// Deletes a foreign key if it exists, in MySQL together with the index the server created for it.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="name">The name of the key.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>True if it existed.</returns>
    public static async Task<bool> DropForeignKeyAsync<T>(this IDbConnection db, string name, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.DropConstraintAsync(EntityModel.For(typeof(T)), name, ConstraintKind.ForeignKey).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes a constraint of any kind if it exists.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="name">The name of the constraint.</param>
    /// <returns>True if it existed.</returns>
    public static bool DropConstraint<T>(this IDbConnection db, string name)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.DropConstraintAsync(EntityModel.For(typeof(T)), name, null).GetResult();
    }

    /// <summary>
    /// Deletes a constraint of any kind if it exists.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="name">The name of the constraint.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>True if it existed.</returns>
    public static async Task<bool> DropConstraintAsync<T>(this IDbConnection db, string name, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.DropConstraintAsync(EntityModel.For(typeof(T)), name, null).ConfigureAwait(false);
    }

    /// <summary>
    /// Finds the constraint of a column. If it has several of them, the kind has to be given.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="property">The property, for example x => x.Name.</param>
    /// <param name="kind">The kind, or null for each one.</param>
    /// <returns>The constraint, or null. Its name is null in SQLite.</returns>
    public static ConstraintInfo? GetConstraint<T>(this IDbConnection db, Expression<Func<T, object?>> property, ConstraintKind? kind = null)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.FindConstraintAsync(EntityModel.For(typeof(T)), executor.GetColumnName(property), kind).GetResult();
    }

    /// <summary>
    /// Finds the constraint of a column. If it has several of them, the kind has to be given.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="property">The property, for example x => x.Name.</param>
    /// <param name="kind">The kind, or null for each one.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The constraint, or null. Its name is null in SQLite.</returns>
    public static async Task<ConstraintInfo?> GetConstraintAsync<T>(
        this IDbConnection db,
        Expression<Func<T, object?>> property,
        ConstraintKind? kind = null,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.FindConstraintAsync(EntityModel.For(typeof(T)), executor.GetColumnName(property), kind).ConfigureAwait(false);
    }

    /// <summary>
    /// Finds the constraint of a column. If it has several of them, the kind has to be given.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="name">The name of the column in the database.</param>
    /// <param name="kind">The kind, or null for each one.</param>
    /// <returns>The constraint, or null. Its name is null in SQLite.</returns>
    public static ConstraintInfo? GetConstraint<T>(this IDbConnection db, string name, ConstraintKind? kind = null)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.FindConstraintAsync(EntityModel.For(typeof(T)), name, kind).GetResult();
    }

    /// <summary>
    /// Finds the constraint of a column. If it has several of them, the kind has to be given.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="name">The name of the column in the database.</param>
    /// <param name="kind">The kind, or null for each one.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The constraint, or null. Its name is null in SQLite.</returns>
    public static async Task<ConstraintInfo?> GetConstraintAsync<T>(
        this IDbConnection db,
        string name,
        ConstraintKind? kind = null,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.FindConstraintAsync(EntityModel.For(typeof(T)), name, kind).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the keys and constraints of the table.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <returns>The constraints. SQLite does not report names and conditions.</returns>
    public static List<ConstraintInfo> GetConstraints<T>(this IDbConnection db)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadConstraintsAsync(EntityModel.For(typeof(T))).GetResult();
    }

    /// <summary>
    /// Gets the keys and constraints of the table.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The constraints. SQLite does not report names and conditions.</returns>
    public static async Task<List<ConstraintInfo>> GetConstraintsAsync<T>(this IDbConnection db, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadConstraintsAsync(EntityModel.For(typeof(T))).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the foreign keys of the table.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <returns>The foreign keys.</returns>
    public static List<ForeignKeyInfo> GetForeignKeys<T>(this IDbConnection db)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadForeignKeysAsync(EntityModel.For(typeof(T))).GetResult();
    }

    /// <summary>
    /// Gets the foreign keys of the table.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The foreign keys.</returns>
    public static async Task<List<ForeignKeyInfo>> GetForeignKeysAsync<T>(this IDbConnection db, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadForeignKeysAsync(EntityModel.For(typeof(T))).ConfigureAwait(false);
    }

    /// <summary>
    /// Adds a primary key.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="properties">A property, or several in the order of the key: x => new { x.A, x.B }.</param>
    public static void AddCompositePrimaryKey<T>(this IDbConnection db, Expression<Func<T, object?>> properties)
    {
        var executor = CommandExecutor.Sync(db);

        executor.AddPrimaryKeyAsync(EntityModel.For(typeof(T)), PropertyExpression.FindColumns(properties)).GetResult();
    }

    /// <summary>
    /// Adds a primary key.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="properties">A property, or several in the order of the key: x => new { x.A, x.B }.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The end of the operation.</returns>
    public static async Task AddCompositePrimaryKeyAsync<T>(
        this IDbConnection db,
        Expression<Func<T, object?>> properties,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        await executor.AddPrimaryKeyAsync(EntityModel.For(typeof(T)), PropertyExpression.FindColumns(properties)).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes the primary key if there is one.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <returns>True if there was one.</returns>
    public static bool DropPrimaryKey<T>(this IDbConnection db)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.DropPrimaryKeyAsync(EntityModel.For(typeof(T))).GetResult();
    }

    /// <summary>
    /// Deletes the primary key if there is one.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>True if there was one.</returns>
    public static async Task<bool> DropPrimaryKeyAsync<T>(this IDbConnection db, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.DropPrimaryKeyAsync(EntityModel.For(typeof(T))).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the primary key.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <returns>The key, or null. Its name is null in SQLite.</returns>
    public static ConstraintInfo? GetPrimaryKey<T>(this IDbConnection db)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.FindPrimaryKeyAsync(EntityModel.For(typeof(T))).GetResult();
    }

    /// <summary>
    /// Gets the primary key.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The key, or null. Its name is null in SQLite.</returns>
    public static async Task<ConstraintInfo?> GetPrimaryKeyAsync<T>(this IDbConnection db, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.FindPrimaryKeyAsync(EntityModel.For(typeof(T))).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates an index.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="properties">A property, or several in the order of the key: x => new { x.A, x.B }.</param>
    /// <param name="isUnique">True for a unique index.</param>
    /// <param name="name">The name, or null for the one of the naming strategy.</param>
    public static void CreateIndex<T>(
        this IDbConnection db,
        Expression<Func<T, object?>> properties,
        bool isUnique = false,
        string? name = null)
    {
        var executor = CommandExecutor.Sync(db);

        executor.CreateIndexAsync(EntityModel.For(typeof(T)), executor.GetIndex(EntityModel.For(typeof(T)), properties, isUnique, name)).GetResult();
    }

    /// <summary>
    /// Creates an index.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="properties">A property, or several in the order of the key: x => new { x.A, x.B }.</param>
    /// <param name="isUnique">True for a unique index.</param>
    /// <param name="name">The name, or null for the one of the naming strategy.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The end of the operation.</returns>
    public static async Task CreateIndexAsync<T>(
        this IDbConnection db,
        Expression<Func<T, object?>> properties,
        bool isUnique = false,
        string? name = null,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        await executor.CreateIndexAsync(EntityModel.For(typeof(T)), executor.GetIndex(EntityModel.For(typeof(T)), properties, isUnique, name)).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes an index if it exists. If it belongs to a constraint, the constraint is deleted.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="name">The name of the index.</param>
    /// <returns>True if it existed.</returns>
    public static bool DropIndex<T>(this IDbConnection db, string name)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.DropIndexAsync(EntityModel.For(typeof(T)), name).GetResult();
    }

    /// <summary>
    /// Deletes an index if it exists. If it belongs to a constraint, the constraint is deleted.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="name">The name of the index.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>True if it existed.</returns>
    public static async Task<bool> DropIndexAsync<T>(this IDbConnection db, string name, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.DropIndexAsync(EntityModel.For(typeof(T)), name).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes the indexes with exactly these columns, whatever their names are. Those of keys and constraints, or with a condition, stay.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="properties">A property, or several in the order of the key: x => new { x.A, x.B }.</param>
    /// <returns>True if there was one.</returns>
    public static bool DropIndex<T>(this IDbConnection db, Expression<Func<T, object?>> properties)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.DropIndexAsync(EntityModel.For(typeof(T)), PropertyExpression.FindColumns(properties)).GetResult();
    }

    /// <summary>
    /// Deletes the indexes with exactly these columns, whatever their names are. Those of keys and constraints, or with a condition, stay.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="properties">A property, or several in the order of the key: x => new { x.A, x.B }.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>True if there was one.</returns>
    public static async Task<bool> DropIndexAsync<T>(
        this IDbConnection db,
        Expression<Func<T, object?>> properties,
        CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.DropIndexAsync(EntityModel.For(typeof(T)), PropertyExpression.FindColumns(properties)).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the indexes of the table or view.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <returns>The indexes.</returns>
    public static List<IndexInfo> GetIndexes<T>(this IDbConnection db)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.ReadIndexesAsync(EntityModel.For(typeof(T))).GetResult();
    }

    /// <summary>
    /// Gets the indexes of the table or view.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The indexes.</returns>
    public static async Task<List<IndexInfo>> GetIndexesAsync<T>(this IDbConnection db, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.ReadIndexesAsync(EntityModel.For(typeof(T))).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates the indexes of the class that are not in the database. An index with another name that has the same columns and is equally
    /// unique is replaced. Indexes of keys and constraints, and those with a condition or included columns, are not touched.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <returns>The names of the new indexes.</returns>
    public static List<string> CreateMissingIndexes<T>(this IDbConnection db)
    {
        var executor = CommandExecutor.Sync(db);

        return executor.CreateMissingIndexesAsync(EntityModel.For(typeof(T))).GetResult();
    }

    /// <summary>
    /// Creates the indexes of the class that are not in the database. An index with another name that has the same columns and is equally
    /// unique is replaced. Indexes of keys and constraints, and those with a condition or included columns, are not touched.
    /// </summary>
    /// <typeparam name="T">The class of the table.</typeparam>
    /// <param name="db">The connection.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>The names of the new indexes.</returns>
    public static async Task<List<string>> CreateMissingIndexesAsync<T>(this IDbConnection db, CancellationToken token = default)
    {
        var executor = CommandExecutor.Async(db, token);

        return await executor.CreateMissingIndexesAsync(EntityModel.For(typeof(T))).ConfigureAwait(false);
    }
}
