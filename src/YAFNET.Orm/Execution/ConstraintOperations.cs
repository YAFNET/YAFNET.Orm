// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using YAF.Orm.Models;
using YAF.Orm.Schemas;

namespace YAF.Orm.Execution;

/// <summary>
/// The changes of keys, constraints and indexes, and of views and functions.
/// </summary>
internal static class ConstraintOperations
{
    public static ValueTask AddForeignKeyAsync(this CommandExecutor executor, EntityModel model, ForeignKeyDefinition key)
    {
        executor.EnsureTablesCanChange("the foreign keys");

        return executor.RunStatementAsync(executor.Dialect.Schema.AddForeignKey(TableDefinitionBuilder.GetName(executor.Dialect, model), key));
    }

    /// <summary>
    /// Deletes a constraint if it exists.
    /// </summary>
    /// <returns>True if it existed.</returns>
    public static async ValueTask<bool> DropConstraintAsync(this CommandExecutor executor, EntityModel model, string name, ConstraintKind? kind)
    {
        Guard.NotNull(name, nameof(name));
        executor.EnsureTablesCanChange("the constraints");

        var table = TableDefinitionBuilder.GetName(executor.Dialect, model);
        var constraints = await executor.ReadConstraintsAsync(table).ConfigureAwait(false);
        var constraint = executor.Find(constraints.Where(other => kind == null || other.Kind == kind), other => other.Name, name);

        if (constraint == null)
        {
            return false;
        }

        var sql = constraint.Kind == ConstraintKind.ForeignKey
            ? executor.Dialect.Schema.DropForeignKey(table, constraint.Name!, await executor.ReadTableAsync(table).ConfigureAwait(false))
            : executor.Dialect.Schema.DropConstraint(table, constraint.Name!, constraint.Kind);
        await executor.RunStatementAsync(sql).ConfigureAwait(false);

        return true;
    }

    public static async ValueTask<ConstraintInfo?> FindConstraintAsync(this CommandExecutor executor, EntityModel model, string column, ConstraintKind? kind)
    {
        Guard.NotNull(column, nameof(column));

        var schema = executor.Dialect.Schema;
        var constraints = await executor.ReadConstraintsAsync(TableDefinitionBuilder.GetName(executor.Dialect, model)).ConfigureAwait(false);
        var found = constraints
            .Where(constraint => (kind == null || constraint.Kind == kind) && constraint.Columns.Contains(column, schema.NameComparer))
            .ToList();

        return found.Count <= 1
            ? found.FirstOrDefault()
            : throw new InvalidOperationException(
                $"The column {column} of {model.Name} has several constraints: {string.Join(", ", found.Select(constraint => $"{constraint.Name} ({constraint.Kind})"))}.");
    }

    public static async ValueTask<ConstraintInfo?> FindPrimaryKeyAsync(this CommandExecutor executor, EntityModel model)
    {
        var constraints = await executor.ReadConstraintsAsync(TableDefinitionBuilder.GetName(executor.Dialect, model)).ConfigureAwait(false);

        return constraints.Find(constraint => constraint.Kind == ConstraintKind.PrimaryKey);
    }

    public static ValueTask AddPrimaryKeyAsync(this CommandExecutor executor, EntityModel model, IReadOnlyList<ColumnModel> columns)
    {
        executor.EnsureTablesCanChange("the primary key");

        var schema = executor.Dialect.Schema;
        var table = TableDefinitionBuilder.GetName(executor.Dialect, model);
        var key = new KeyDefinition(
            schema.LimitName(schema.GetPrimaryKeyName(table.Name)),
            TableDefinitionBuilder.GetColumnNames(executor.Dialect, columns));

        return executor.RunStatementAsync(schema.AddPrimaryKey(table, key));
    }

    public static async ValueTask<bool> DropPrimaryKeyAsync(this CommandExecutor executor, EntityModel model)
    {
        executor.EnsureTablesCanChange("the primary key");

        var key = await executor.FindPrimaryKeyAsync(model).ConfigureAwait(false);

        if (key == null)
        {
            return false;
        }

        var table = TableDefinitionBuilder.GetName(executor.Dialect, model);
        await executor.RunStatementAsync(executor.Dialect.Schema.DropConstraint(table, key.Name!, ConstraintKind.PrimaryKey)).ConfigureAwait(false);

        return true;
    }

    public static ValueTask CreateIndexAsync(this CommandExecutor executor, EntityModel model, IndexDefinition index)
    {
        return executor.RunStatementAsync(executor.Dialect.Schema.CreateIndex(TableDefinitionBuilder.GetName(executor.Dialect, model), index));
    }

    /// <summary>
    /// Deletes an index of a table or view if it exists.
    /// </summary>
    public static async ValueTask<bool> DropIndexAsync(this CommandExecutor executor, ObjectName table, string name)
    {
        Guard.NotNull(name, nameof(name));

        var indexes = await executor.ReadIndexesAsync(table).ConfigureAwait(false);
        var index = executor.Find(indexes, other => other.Name, name);

        if (index == null)
        {
            return false;
        }

        await executor.RunStatementAsync(executor.Dialect.Schema.DropIndex(table, index)).ConfigureAwait(false);

        return true;
    }

    /// <summary>
    /// Deletes the indexes that have exactly these columns. Those of keys and constraints stay.
    /// </summary>
    public static async ValueTask<bool> DropIndexAsync(this CommandExecutor executor, EntityModel model, IReadOnlyList<ColumnModel> columns)
    {
        var schema = executor.Dialect.Schema;
        var table = TableDefinitionBuilder.GetName(executor.Dialect, model);
        var names = TableDefinitionBuilder.GetColumnNames(executor.Dialect, columns);
        var indexes = await executor.ReadIndexesAsync(table).ConfigureAwait(false);
        var found = indexes.Where(index => IndexMatch.IsFree(index) && index.Columns.SequenceEqual(names, schema.NameComparer)).ToList();

        await executor.RunStatementsAsync([.. found.Select(index => schema.DropIndex(table, index))]).ConfigureAwait(false);

        return found.Count > 0;
    }

    /// <summary>
    /// Creates the indexes of the model that are not in the database. The new index comes before the old one is deleted, in MySQL a foreign key
    /// always needs one.
    /// </summary>
    /// <returns>The names of the new indexes.</returns>
    public static async ValueTask<List<string>> CreateMissingIndexesAsync(this CommandExecutor executor, EntityModel model)
    {
        var schema = executor.Dialect.Schema;
        var table = TableDefinitionBuilder.Build(executor.Dialect, model);
        var known = await executor.ReadIndexesAsync(table.Name).ConfigureAwait(false);
        var statements = new List<string>();
        var created = new List<string>();

        foreach (var index in table.Indexes)
        {
            var sameName = known.Find(other => schema.NameComparer.Equals(other.Name, index.Name));

            if (sameName != null)
            {
                if (IndexMatch.IsEqual(schema, index, sameName) || !IndexMatch.IsFree(sameName) || sameName.HasOwnCollation)
                {
                    continue;
                }

                statements.AddRange(schema.ReplaceIndex(table.Name, index, sameName));
            }
            else
            {
                statements.Add(schema.CreateIndex(table.Name, index));
            }

            statements.AddRange(known
                .Where(other => IndexMatch.CanReplace(schema, index, other) && !table.Indexes.Any(wanted => schema.NameComparer.Equals(wanted.Name, other.Name)))
                .Select(other => schema.DropIndex(table.Name, other)));
            created.Add(index.Name);
        }

        await executor.RunStatementsAsync(statements).ConfigureAwait(false);

        return created;
    }

    public static ValueTask CreateViewAsync(this CommandExecutor executor, EntityModel model, string select, bool isIndexed)
    {
        Guard.NotNull(select, nameof(select));

        return executor.RunStatementAsync(executor.Dialect.Schema.CreateView(TableDefinitionBuilder.GetName(executor.Dialect, model), select, isIndexed));
    }

    public static async ValueTask<bool> DropViewAsync(this CommandExecutor executor, EntityModel model)
    {
        var view = TableDefinitionBuilder.GetName(executor.Dialect, model);

        if (!await executor.ViewExistsAsync(view).ConfigureAwait(false))
        {
            return false;
        }

        await executor.RunStatementAsync(executor.Dialect.Schema.DropView(view)).ConfigureAwait(false);

        return true;
    }

    public static ValueTask CreateViewIndexAsync(this CommandExecutor executor, EntityModel model, string name, IReadOnlyList<ColumnModel> columns)
    {
        var view = TableDefinitionBuilder.GetName(executor.Dialect, model);
        var index = TableDefinitionBuilder.BuildIndex(executor.Dialect, model, columns, true, GetViewIndexName(view, name));

        return executor.RunStatementAsync(executor.Dialect.Schema.CreateViewIndex(view, index));
    }

    public static ValueTask<bool> DropViewIndexAsync(this CommandExecutor executor, EntityModel model, string name)
    {
        var view = TableDefinitionBuilder.GetName(executor.Dialect, model);

        return executor.DropIndexAsync(view, GetViewIndexName(view, name));
    }

    /// <summary>
    /// Deletes a function. PostgreSQL can have several with the same name and other parameters, all of them are deleted.
    /// </summary>
    public static async ValueTask<bool> DropFunctionAsync(this CommandExecutor executor, string name)
    {
        Guard.NotNull(name, nameof(name));

        if (executor.Dialect.Schema.GetFunctionsQuery(TableDefinitionBuilder.CreateName(executor.Dialect, executor.Dialect.Naming.GetSchema(name), name)) is not { } query)
        {
            return false;
        }

        var functions = await executor.ReadTextsAsync(query).ConfigureAwait(false);
        await executor.RunStatementsAsync(functions.ConvertAll(function => "DROP FUNCTION " + function)).ConfigureAwait(false);

        return functions.Count > 0;
    }

    private static string GetViewIndexName(ObjectName view, string name)
    {
        return $"{view}_{Guard.NotNull(name, nameof(name))}";
    }

    /// <summary>
    /// Finds an object by name. The exact name comes first, then the shortened one of a long name, then one with other upper and lower case:
    /// in PostgreSQL the unique constraints are lower case.
    /// </summary>
    private static T? Find<T>(this CommandExecutor executor, IEnumerable<T> objects, Func<T, string?> getName, string name)
        where T : class
    {
        var schema = executor.Dialect.Schema;
        string[] names = [name, schema.LimitName(name), schema.LimitName(name.ToLowerInvariant())];
        var all = objects.ToList();

        foreach (var comparer in new[] { StringComparer.Ordinal, StringComparer.OrdinalIgnoreCase })
        {
            foreach (var candidate in names)
            {
                var found = all.FindAll(other => comparer.Equals(getName(other), candidate));

                if (found.Count > 0)
                {
                    return found.Count == 1
                        ? found[0]
                        : throw new InvalidOperationException($"There are several objects with the name {name} that only differ in upper and lower case.");
                }
            }
        }

        return null;
    }
}
