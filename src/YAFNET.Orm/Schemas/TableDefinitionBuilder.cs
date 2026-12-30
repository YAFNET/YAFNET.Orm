// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;

using YAF.Orm.Models;

namespace YAF.Orm.Schemas;

/// <summary>
/// Builds the definition of a table from its model.
/// </summary>
internal static class TableDefinitionBuilder
{
    public static TableDefinition Build(Dialect dialect, EntityModel model)
    {
        var schema = dialect.Schema;
        var name = GetName(dialect, model);
        var key = GetPrimaryKey(model);
        var keyColumns = GetColumnNames(dialect, key);

        return new TableDefinition(
            name,
            model.Name,
            [.. model.Columns.Select(column => schema.DefineColumn(column, key.Contains(column)))],
            new KeyDefinition(schema.LimitName(schema.GetPrimaryKeyName(name.Name)), keyColumns),
            [
                .. model.UniqueConstraints.Select(columns => new KeyDefinition(
                    schema.LimitName(schema.GetUniqueConstraintName(name.Name, columns.Select(column => column.Property.Name))),
                    GetColumnNames(dialect, columns)))
            ],
            [.. model.Columns.Where(column => column.ReferencedType != null).Select(column => BuildForeignKey(dialect, model, column))],
            [
                .. model.Columns
                    .Where(column => column.Index != null && !(key.Count == 1 && key[0] == column))
                    .Select(column => BuildIndex(dialect, model, [column], column.Index!.IsUnique)),
                .. model.CompositeIndexes.Select(index => BuildIndex(dialect, model, index.Columns, index.IsUnique))
            ]);
    }

    /// <summary>
    /// Gets the name of a table or view in the database.
    /// </summary>
    public static ObjectName GetName(Dialect dialect, EntityModel model)
    {
        return CreateName(dialect, dialect.Naming.GetSchema(model.TableName), dialect.Naming.GetTableName(model.TableName));
    }

    /// <summary>
    /// Gets the name of an object that has its name in the database already.
    /// </summary>
    public static ObjectName CreateName(Dialect dialect, string? schema, string name)
    {
        return string.IsNullOrEmpty(schema) || dialect.Schema.HasSchemas
            ? new ObjectName(schema, dialect.Schema.CheckName(name))
            : throw new NotSupportedException($"A table can't have a schema in {dialect.ServerName}, the naming strategy gives '{schema}' to {name}.");
    }

    /// <summary>
    /// Gets the foreign key of a property with the attribute References or ForeignKey.
    /// </summary>
    public static ForeignKeyDefinition BuildForeignKey(Dialect dialect, EntityModel model, ColumnModel column)
    {
        var referenced = EntityModel.For(
            column.ReferencedType ?? throw new InvalidOperationException($"{model.Name}.{column.Property.Name} has no attribute for a foreign key."));
        var key = GetPrimaryKey(referenced);

        return key.Count == 1
            ? BuildForeignKey(dialect, model, column, referenced, key[0], column.OnDelete, null)
            : throw new InvalidOperationException(
                $"{model.Name}.{column.Property.Name} can't reference {referenced.Name}, its primary key has {key.Count} columns.");
    }

    public static ForeignKeyDefinition BuildForeignKey(
        Dialect dialect,
        EntityModel model,
        ColumnModel column,
        EntityModel referenced,
        ColumnModel referencedColumn,
        string? onDelete,
        string? name)
    {
        var columnName = dialect.Naming.GetColumnName(column.Name);
        var referencedTable = GetName(dialect, referenced);

        return new ForeignKeyDefinition(
            dialect.Schema.LimitName(name ?? $"FK_{GetName(dialect, model)}_{referencedTable}_{columnName}"),
            [columnName],
            referencedTable,
            [dialect.Naming.GetColumnName(referencedColumn.Name)],
            ForeignKeyRule.Parse(onDelete));
    }

    public static IndexDefinition BuildIndex(Dialect dialect, EntityModel model, IReadOnlyList<ColumnModel> columns, bool isUnique, string? name = null)
    {
        var names = GetColumnNames(dialect, columns);

        return new IndexDefinition(
            dialect.Schema.LimitName(name ?? dialect.Naming.GetIndexName(model.Name, string.Join("_", names), isUnique)),
            names,
            isUnique);
    }

    public static IReadOnlyList<string> GetColumnNames(Dialect dialect, IEnumerable<ColumnModel> columns)
    {
        return [.. columns.Select(column => dialect.Naming.GetColumnName(column.Name))];
    }

    /// <summary>
    /// Gets the key of the table. A class without one gets its first column: existing databases have it like this. The methods that find a
    /// row by its key do not use it.
    /// </summary>
    private static IReadOnlyList<ColumnModel> GetPrimaryKey(EntityModel model)
    {
        return model.PrimaryKey.Count > 0 ? model.PrimaryKey : [model.Columns[0]];
    }
}
