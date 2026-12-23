// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using SlimRow.Models;
using SlimRow.Schemas;

namespace SlimRow.Execution;

/// <summary>
/// The changes of tables and columns.
/// </summary>
internal static class SchemaOperations
{
    public static async ValueTask CreateTableAsync(this CommandExecutor executor, EntityModel model)
    {
        var table = TableDefinitionBuilder.Build(executor.Dialect, model);

        await executor.RunStatementsAsync(executor.Dialect.Schema.CreateTableStatements(table)).ConfigureAwait(false);
    }

    public static async ValueTask<bool> CreateTableIfNotExistsAsync(this CommandExecutor executor, EntityModel model)
    {
        if (await executor.TableExistsAsync(TableDefinitionBuilder.GetName(executor.Dialect, model)).ConfigureAwait(false))
        {
            return false;
        }

        await executor.CreateTableAsync(model).ConfigureAwait(false);

        return true;
    }

    public static async ValueTask<bool> DropTableAsync(this CommandExecutor executor, ObjectName table)
    {
        if (!await executor.TableExistsAsync(table).ConfigureAwait(false))
        {
            return false;
        }

        await executor.RunStatementAsync(executor.Dialect.Schema.DropTable(table)).ConfigureAwait(false);

        return true;
    }

    public static async ValueTask<bool> ColumnExistsAsync(this CommandExecutor executor, ObjectName table, string name)
    {
        return await executor.FindColumnAsync(table, name).ConfigureAwait(false) != null;
    }

    /// <summary>
    /// Gets a column that has to exist.
    /// </summary>
    public static async ValueTask<ColumnInfo> GetColumnAsync(this CommandExecutor executor, ObjectName table, string name)
    {
        return await executor.FindColumnAsync(table, name).ConfigureAwait(false)
               ?? throw new InvalidOperationException($"The table {table} with the column {name} is not in the database.");
    }

    public static ValueTask AddColumnAsync(this CommandExecutor executor, EntityModel model, ColumnModel column)
    {
        var schema = executor.Dialect.Schema;
        var foreignKey = schema.AddsForeignKeyWithColumn && column.ReferencedType != null
            ? TableDefinitionBuilder.BuildForeignKey(executor.Dialect, model, column)
            : null;

        return executor.RunStatementAsync(schema.AddColumn(
            TableDefinitionBuilder.GetName(executor.Dialect, model),
            schema.DefineColumn(column, false),
            foreignKey));
    }

    public static async ValueTask AlterColumnAsync(this CommandExecutor executor, EntityModel model, ColumnModel column, string? oldName)
    {
        var schema = executor.Dialect.Schema;
        executor.EnsureTablesCanChange("a column");

        var table = TableDefinitionBuilder.GetName(executor.Dialect, model);
        var definition = schema.DefineColumn(column, model.PrimaryKey.Contains(column));
        var current = await executor.GetColumnAsync(table, oldName ?? definition.Name).ConfigureAwait(false);

        if (definition.IsAutoIncrement != current.IsAutoIncrement && !schema.CanChangeAutoIncrement)
        {
            throw new NotSupportedException(
                $"{executor.Dialect.ServerName} can't change whether the values of the existing column {table}.{current.Name} are generated.");
        }

        await executor.RunStatementsAsync(schema.AlterColumn(table, definition, current)).ConfigureAwait(false);
    }

    public static async ValueTask DropColumnAsync(this CommandExecutor executor, ObjectName table, string name)
    {
        var current = await executor.GetColumnAsync(table, name).ConfigureAwait(false);

        await executor.RunStatementsAsync(executor.Dialect.Schema.DropColumn(table, current.Name, current.DefaultName)).ConfigureAwait(false);
    }

    public static ValueTask RebuildTableAsync(this CommandExecutor executor, EntityModel model, bool dropColumns)
    {
        return executor.Dialect.Schema.RebuildTableAsync(
            new SchemaSession(executor),
            TableDefinitionBuilder.Build(executor.Dialect, model),
            dropColumns);
    }

    /// <summary>
    /// Compares the tables one after the other.
    /// </summary>
    public static async ValueTask<List<SchemaChange>> CompareAsync(this CommandExecutor executor, IEnumerable<Type> types, SchemaDiffOptions? options)
    {
        var schema = executor.Dialect.Schema;
        var ignored = new HashSet<string>(options?.IgnoreTables ?? [], StringComparer.OrdinalIgnoreCase);
        var changes = new List<SchemaChange>();

        foreach (var model in Guard.NotNull(types, nameof(types)).Select(EntityModel.For))
        {
            var table = TableDefinitionBuilder.Build(executor.Dialect, model);

            if (ignored.Contains(table.Name.Name) || ignored.Contains(model.TableName))
            {
                continue;
            }

            if (await executor.TableExistsAsync(table.Name).ConfigureAwait(false))
            {
                changes.AddRange(new SchemaComparer(schema, table, await executor.ReadTableAsync(table.Name).ConfigureAwait(false)).Compare());
            }
            else
            {
                changes.Add(SchemaComparer.CreateTable(schema, table));
            }
        }

        return changes;
    }

    /// <summary>
    /// Runs a statement without parameters.
    /// </summary>
    public static async ValueTask RunStatementAsync(this CommandExecutor executor, string sql)
    {
        await executor.ExecuteAsync(new SqlStatement(sql, [])).ConfigureAwait(false);
    }

    /// <summary>
    /// Runs statements in a transaction if the database can roll them back.
    /// </summary>
    public static async ValueTask RunStatementsAsync(this CommandExecutor executor, IReadOnlyList<string> statements)
    {
        if (statements.Count > 1 && executor.Dialect.Schema.HasTransactions)
        {
            await executor.RunInTransactionAsync(RunAllAsync).ConfigureAwait(false);
        }
        else
        {
            await RunAllAsync().ConfigureAwait(false);
        }

        async ValueTask<bool> RunAllAsync()
        {
            foreach (var statement in statements)
            {
                await executor.RunStatementAsync(statement).ConfigureAwait(false);
            }

            return true;
        }
    }

    public static void EnsureTablesCanChange(this CommandExecutor executor, string part)
    {
        if (!executor.Dialect.Schema.CanAlterTables)
        {
            throw new NotSupportedException($"{executor.Dialect.ServerName} can't change {part} of an existing table. RebuildTable creates the table again.");
        }
    }

    private static async ValueTask<ColumnInfo?> FindColumnAsync(this CommandExecutor executor, ObjectName table, string name)
    {
        Guard.NotNull(name, nameof(name));
        var columns = await executor.ReadColumnsAsync(table).ConfigureAwait(false);

        return columns.Find(column => executor.Dialect.Schema.NameComparer.Equals(column.Name, name));
    }
}
