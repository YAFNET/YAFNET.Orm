// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;
using System.Linq.Expressions;
using System.Threading.Tasks;

using SlimRow.Expressions;
using SlimRow.Models;
using SlimRow.Schemas;

namespace SlimRow.Execution;

/// <summary>
/// The operations of the schema for a class and its properties instead of names in the database.
/// </summary>
internal static class SchemaModelOperations
{
    public static string GetColumnName(this CommandExecutor executor, LambdaExpression property)
    {
        return executor.Dialect.Naming.GetColumnName(PropertyExpression.FindColumn(property).Name);
    }

    public static ForeignKeyDefinition GetForeignKey(this CommandExecutor executor, EntityModel model, LambdaExpression property)
    {
        return TableDefinitionBuilder.BuildForeignKey(executor.Dialect, model, PropertyExpression.FindColumn(property));
    }

    public static ForeignKeyDefinition GetForeignKey(
        this CommandExecutor executor,
        EntityModel model,
        LambdaExpression property,
        LambdaExpression referencedProperty,
        string? onDelete,
        string? name)
    {
        var referencedColumn = PropertyExpression.FindColumn(referencedProperty);

        return TableDefinitionBuilder.BuildForeignKey(
            executor.Dialect,
            model,
            PropertyExpression.FindColumn(property),
            EntityModel.For(referencedProperty.Parameters[0].Type),
            referencedColumn,
            onDelete,
            name);
    }

    public static IndexDefinition GetIndex(this CommandExecutor executor, EntityModel model, LambdaExpression properties, bool isUnique, string? name)
    {
        return TableDefinitionBuilder.BuildIndex(executor.Dialect, model, PropertyExpression.FindColumns(properties), isUnique, name);
    }

    public static ValueTask<bool> TableExistsAsync(this CommandExecutor executor, EntityModel model)
    {
        return executor.TableExistsAsync(executor.GetName(model));
    }

    public static ValueTask<bool> ViewExistsAsync(this CommandExecutor executor, EntityModel model)
    {
        return executor.ViewExistsAsync(executor.GetName(model));
    }

    public static ValueTask<bool> DropTableAsync(this CommandExecutor executor, EntityModel model)
    {
        return executor.DropTableAsync(executor.GetName(model));
    }

    public static ValueTask<bool> DropTableAsync(this CommandExecutor executor, string name)
    {
        Guard.NotNull(name, nameof(name));

        return executor.DropTableAsync(TableDefinitionBuilder.CreateName(executor.Dialect, executor.Dialect.Naming.GetSchema(name), name));
    }

    public static ValueTask<bool> ColumnExistsAsync(this CommandExecutor executor, EntityModel model, string name)
    {
        return executor.ColumnExistsAsync(executor.GetName(model), name);
    }

    public static ValueTask DropColumnAsync(this CommandExecutor executor, EntityModel model, string name)
    {
        return executor.DropColumnAsync(executor.GetName(model), name);
    }

    public static async ValueTask<string> ReadDataTypeAsync(this CommandExecutor executor, EntityModel model, string name)
    {
        return (await executor.GetColumnAsync(executor.GetName(model), name).ConfigureAwait(false)).DataType;
    }

    public static async ValueTask<int?> ReadMaxLengthAsync(this CommandExecutor executor, EntityModel model, string name)
    {
        return (await executor.GetColumnAsync(executor.GetName(model), name).ConfigureAwait(false)).MaxLength;
    }

    public static async ValueTask<bool> ReadIsNullableAsync(this CommandExecutor executor, EntityModel model, string name)
    {
        return (await executor.GetColumnAsync(executor.GetName(model), name).ConfigureAwait(false)).IsNullable;
    }

    public static ValueTask<List<ColumnInfo>> ReadColumnsAsync(this CommandExecutor executor, EntityModel model)
    {
        return executor.ReadColumnsAsync(executor.GetName(model));
    }

    public static ValueTask<List<ConstraintInfo>> ReadConstraintsAsync(this CommandExecutor executor, EntityModel model)
    {
        return executor.ReadConstraintsAsync(executor.GetName(model));
    }

    public static ValueTask<List<ForeignKeyInfo>> ReadForeignKeysAsync(this CommandExecutor executor, EntityModel model)
    {
        return executor.ReadForeignKeysAsync(executor.GetName(model));
    }

    public static ValueTask<List<IndexInfo>> ReadIndexesAsync(this CommandExecutor executor, EntityModel model)
    {
        return executor.ReadIndexesAsync(executor.GetName(model));
    }

    public static ValueTask<bool> DropIndexAsync(this CommandExecutor executor, EntityModel model, string name)
    {
        return executor.DropIndexAsync(executor.GetName(model), name);
    }

    private static ObjectName GetName(this CommandExecutor executor, EntityModel model)
    {
        return TableDefinitionBuilder.GetName(executor.Dialect, model);
    }
}
