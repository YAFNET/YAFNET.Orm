// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using YAF.Orm.Schemas;

namespace YAF.Orm.SqlServer;

/// <summary>
/// The SQL of SQL Server for tables and views.
/// </summary>
internal sealed class SqlServerSchema(SqlServerDialect dialect) : SchemaDialect(dialect)
{
    private const int MaxTextLength = 4000;

    private static readonly char[] Parentheses = ['(', ')'];

    /// <inheritdoc />
    public override int MaxNameLength => 128;

    /// <inheritdoc />
    protected override string? GetColumnType(Type type)
    {
        if (type == typeof(Guid))
        {
            return "UNIQUEIDENTIFIER";
        }

        if (type == typeof(byte[]))
        {
            return "VARBINARY(MAX)";
        }

        return Type.GetTypeCode(type) switch
        {
            TypeCode.Int32 => "INT",
            TypeCode.Int64 => "BIGINT",
            TypeCode.Decimal => "DECIMAL(38,10)",
            TypeCode.Double => "FLOAT",
            TypeCode.Boolean => "BIT",
            TypeCode.DateTime => "DATETIME",
            _ => null
        };
    }

    /// <inheritdoc />
    protected override string GetTextType(int? length, bool isMaxText)
    {
        var characters = length ?? MaxTextLength;

        return isMaxText || characters > MaxTextLength ? "NVARCHAR(MAX)" : $"NVARCHAR({characters.ToString(CultureInfo.InvariantCulture)})";
    }

    /// <summary>
    /// Changes a type to the form that is compared. NUMERIC is another name for DECIMAL.
    /// </summary>
    /// <param name="type">The type in upper case.</param>
    /// <returns>The changed type.</returns>
    protected override string NormalizeType(string type)
    {
        return type.StartsWith("NUMERIC", StringComparison.Ordinal) ? "DECIMAL" + type.Substring("NUMERIC".Length) : type;
    }

    /// <summary>
    /// Writes a default value with the parentheses the server puts around it. Dates and GUIDs are plain texts, the server would store a CAST
    /// as an expression.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The SQL.</returns>
    protected override string FormatDefault(object value)
    {
        return value switch
        {
            string or byte[] => $"({base.FormatDefault(value)})",
            DateTime date => $"('{date.ToString("yyyy-MM-dd'T'HH:mm:ss.fff", CultureInfo.InvariantCulture)}')",
            Guid guid => $"('{guid.ToString("D").ToUpperInvariant()}')",
            _ => $"(({base.FormatDefault(value)}))"
        };
    }

    /// <inheritdoc />
    protected override string DefineColumn(ColumnDefinition column, bool isKey)
    {
        return $"{this.Dialect.QuoteName(column.Name)} {column.Type}{(column.IsAutoIncrement ? " IDENTITY(1,1)" : string.Empty)}"
               + $"{DefineNullAndDefault(column)}{(isKey ? " PRIMARY KEY" : string.Empty)}";
    }

    /// <summary>
    /// Gets the statements that change a column. The server would take the collation of the database if the statement had none.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="column">The column as it should be.</param>
    /// <param name="current">The column as it is.</param>
    /// <returns>The statements.</returns>
    public override IReadOnlyList<string> AlterColumn(ObjectName table, ColumnDefinition column, ColumnInfo current)
    {
        var name = this.Quote(table);
        var statements = new List<string>();

        if (current.Name != column.Name)
        {
            statements.Add(
                $"EXEC sp_rename {this.Dialect.QuoteValue($"{name}.{this.Dialect.QuoteName(current.Name)}")}, {this.Dialect.QuoteValue(column.Name)}, N'COLUMN'");
        }

        var collation = current.Collation == null || !IsText(column.Type) ? string.Empty : " COLLATE " + current.Collation;
        statements.Add($"ALTER TABLE {name} ALTER COLUMN {this.Dialect.QuoteName(column.Name)} {column.Type}{collation} {(column.IsNullable ? "NULL" : "NOT NULL")}");

        return statements;
    }

    /// <summary>
    /// Checks if the column can be changed while its index, key or default exists. The server only allows a longer text then.
    /// </summary>
    /// <param name="column">The column as it should be.</param>
    /// <param name="current">The column as it is.</param>
    /// <param name="table">The table in the database.</param>
    /// <returns>True if it can be changed.</returns>
    public override bool CanAlterColumn(ColumnDefinition column, ColumnInfo current, TableInfo table)
    {
        if (!base.CanAlterColumn(column, current, table))
        {
            return false;
        }

        var isLongerText = GetTypeName(column.Type) == GetTypeName(current.Type)
                           && (column.Type == current.Type || (current.MaxLength != null && !(GetLength(column.Type) < current.MaxLength)));
        var kinds = table.Constraints
            .Where(constraint => constraint.Columns.Contains(current.Name, this.NameComparer))
            .Select(constraint => constraint.Kind)
            .ToList();

        if (kinds.Contains(ConstraintKind.PrimaryKey) || kinds.Contains(ConstraintKind.ForeignKey))
        {
            return false;
        }

        // the server changes nothing that belongs to the condition of an index
        if (table.Indexes.Any(index => index.Condition?.IndexOf(this.Dialect.QuoteName(current.Name), StringComparison.OrdinalIgnoreCase) >= 0))
        {
            return false;
        }

        if (table.Indexes.Any(index => index.IncludedColumns.Contains(current.Name, this.NameComparer))
            && !(isLongerText && (column.IsNullable || !current.IsNullable)))
        {
            return false;
        }

        // a text can be longer, but not MAX: it can't belong to an index
        var isInIndex = kinds.Contains(ConstraintKind.Unique)
                        || kinds.Contains(ConstraintKind.Check)
                        || table.Indexes.Any(index => index.Columns.Contains(current.Name, this.NameComparer));

        return isInIndex
            ? isLongerText && column.IsNullable == current.IsNullable && GetLength(column.Type) != null
            : !kinds.Contains(ConstraintKind.Default) || GetTypeName(column.Type) == GetTypeName(current.Type);
    }

    /// <summary>
    /// Gets the statements that delete a column. Its default is a constraint that would prevent it.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="name">The name of the column.</param>
    /// <param name="defaultName">The name of the constraint for its default, or null.</param>
    /// <returns>The statements.</returns>
    public override IReadOnlyList<string> DropColumn(ObjectName table, string name, string? defaultName)
    {
        var statements = base.DropColumn(table, name, defaultName);

        return defaultName == null ? statements : [this.DropConstraint(table, defaultName, ConstraintKind.Default), .. statements];
    }

    /// <inheritdoc />
    public override IReadOnlyList<string> AlterDefault(ObjectName table, ColumnDefinition column, ColumnInfo current)
    {
        var statements = new List<string>();

        if (current.DefaultName != null)
        {
            statements.Add(this.DropConstraint(table, current.DefaultName, ConstraintKind.Default));
        }

        if (column.Default != null)
        {
            statements.Add($"ALTER TABLE {this.Quote(table)} ADD DEFAULT {column.Default} FOR {this.Dialect.QuoteName(column.Name)}");
        }

        return statements;
    }

    /// <inheritdoc />
    public override string DropIndex(ObjectName table, IndexInfo index)
    {
        if (!index.IsPrimaryKey && !index.IsConstraint)
        {
            return $"DROP INDEX {this.Dialect.QuoteName(index.Name)} ON {this.Quote(table)}";
        }

        return this.DropConstraint(table, index.Name, index.IsPrimaryKey ? ConstraintKind.PrimaryKey : ConstraintKind.Unique);
    }

    /// <summary>
    /// Gets the statement that creates a view. A view with an index has to be bound to the schema of its tables.
    /// </summary>
    /// <param name="view">The view.</param>
    /// <param name="select">The SELECT.</param>
    /// <param name="isIndexed">True if the view gets an index later.</param>
    /// <returns>The SQL.</returns>
    public override string CreateView(ObjectName view, string select, bool isIndexed)
    {
        return $"CREATE VIEW {this.Quote(view)}{(isIndexed ? " WITH SCHEMABINDING" : string.Empty)} AS {select}";
    }

    /// <inheritdoc />
    public override string CreateViewIndex(ObjectName view, IndexDefinition index)
    {
        return $"CREATE UNIQUE CLUSTERED INDEX {this.Dialect.QuoteName(index.Name)} ON {this.Quote(view)} ({this.QuoteColumns(index.Columns)})";
    }

    /// <inheritdoc />
    public override SqlFragment GetTablesQuery(string? schema)
    {
        return SqlFragment.Of(
            "SELECT name FROM sys.tables WHERE is_ms_shipped = 0 AND schema_id = ",
            string.IsNullOrEmpty(schema) ? "SCHEMA_ID()" : SqlFragment.Of("SCHEMA_ID(", SqlFragment.Parameter(schema), ")"),
            " ORDER BY name");
    }

    /// <inheritdoc />
    public override SqlFragment GetTableQuery(ObjectName table)
    {
        return SqlFragment.Of("SELECT 1 FROM sys.tables WHERE object_id = ", this.GetId(table));
    }

    /// <inheritdoc />
    public override SqlFragment GetViewQuery(ObjectName view)
    {
        return SqlFragment.Of("SELECT 1 FROM sys.views WHERE object_id = ", this.GetId(view));
    }

    /// <inheritdoc />
    public override SqlFragment GetFunctionsQuery(ObjectName function)
    {
        return SqlFragment.Of(
            "SELECT QUOTENAME(SCHEMA_NAME(schema_id)) + N'.' + QUOTENAME(name) FROM sys.objects WHERE type IN ('FN', 'IF', 'TF', 'FS', 'FT') AND object_id = ",
            this.GetId(function));
    }

    /// <inheritdoc />
    public override SqlFragment GetColumnsQuery(ObjectName table)
    {
        return SqlFragment.Of(
            """
            SELECT c.name AS Name, t.name AS DataType,
                   t.name + CASE
                       WHEN t.name IN ('nvarchar', 'nchar', 'varchar', 'char', 'varbinary', 'binary') AND c.max_length = -1 THEN N'(max)'
                       WHEN t.name IN ('nvarchar', 'nchar') THEN N'(' + CAST(c.max_length / 2 AS NVARCHAR(10)) + N')'
                       WHEN t.name IN ('varchar', 'char', 'varbinary', 'binary') THEN N'(' + CAST(c.max_length AS NVARCHAR(10)) + N')'
                       WHEN t.name IN ('decimal', 'numeric') THEN N'(' + CAST(c.precision AS NVARCHAR(10)) + N',' + CAST(c.scale AS NVARCHAR(10)) + N')'
                       WHEN t.name IN ('datetime2', 'datetimeoffset', 'time') THEN N'(' + CAST(c.scale AS NVARCHAR(10)) + N')'
                       ELSE N'' END AS Type,
                   CASE WHEN c.max_length = -1 THEN NULL
                        WHEN t.name IN ('nvarchar', 'nchar') THEN c.max_length / 2
                        WHEN t.name IN ('varchar', 'char') THEN CAST(c.max_length AS INT) END AS MaxLength,
                   c.is_nullable AS IsNullable, d.definition AS DefaultValue, d.name AS DefaultName, c.is_identity AS IsAutoIncrement,
                   CASE WHEN c.collation_name <> CAST(DATABASEPROPERTYEX(DB_NAME(), 'Collation') AS NVARCHAR(128)) THEN c.collation_name END AS CollationName
            FROM sys.columns c
            JOIN sys.types t ON t.user_type_id = c.user_type_id
            LEFT JOIN sys.default_constraints d ON d.object_id = c.default_object_id
            WHERE c.object_id = 
            """,
            this.GetId(table),
            " ORDER BY c.column_id");
    }

    /// <inheritdoc />
    public override SqlFragment GetConstraintsQuery(ObjectName table)
    {
        return SqlFragment.Of(
            """
            SELECT x.Id, x.Name, x.Kind, c.name AS ColumnName
            FROM (
                SELECT CAST(k.object_id AS NVARCHAR(20)) AS Id, k.name AS Name, CASE k.type WHEN 'PK' THEN 'p' ELSE 'u' END AS Kind,
                       k.parent_object_id AS TableId, i.column_id AS ColumnId, i.key_ordinal AS Position
                FROM sys.key_constraints k
                JOIN sys.index_columns i ON i.object_id = k.parent_object_id AND i.index_id = k.unique_index_id AND i.is_included_column = 0
                UNION ALL
                SELECT CAST(f.object_id AS NVARCHAR(20)), f.name, 'f', f.parent_object_id, k.parent_column_id, k.constraint_column_id
                FROM sys.foreign_keys f
                JOIN sys.foreign_key_columns k ON k.constraint_object_id = f.object_id
                UNION ALL
                SELECT CAST(object_id AS NVARCHAR(20)), name, 'c', parent_object_id, parent_column_id, 0 FROM sys.check_constraints
                UNION ALL
                SELECT CAST(object_id AS NVARCHAR(20)), name, 'd', parent_object_id, parent_column_id, 0 FROM sys.default_constraints) x
            LEFT JOIN sys.columns c ON c.object_id = x.TableId AND c.column_id = x.ColumnId
            WHERE x.TableId = 
            """,
            this.GetId(table),
            " ORDER BY x.Name, x.Position");
    }

    /// <inheritdoc />
    public override SqlFragment GetForeignKeysQuery(ObjectName table)
    {
        return SqlFragment.Of(
            """
            SELECT CAST(f.object_id AS NVARCHAR(20)) AS Id, f.name AS Name, c.name AS ColumnName, SCHEMA_NAME(t.schema_id) AS ReferencedSchema,
                   t.name AS ReferencedTable, r.name AS ReferencedColumn, f.delete_referential_action_desc AS OnDelete,
                   f.update_referential_action_desc AS OnUpdate
            FROM sys.foreign_keys f
            JOIN sys.foreign_key_columns k ON k.constraint_object_id = f.object_id
            JOIN sys.columns c ON c.object_id = k.parent_object_id AND c.column_id = k.parent_column_id
            JOIN sys.tables t ON t.object_id = k.referenced_object_id
            JOIN sys.columns r ON r.object_id = k.referenced_object_id AND r.column_id = k.referenced_column_id
            WHERE f.parent_object_id = 
            """,
            this.GetId(table),
            " ORDER BY f.name, k.constraint_column_id");
    }

    /// <inheritdoc />
    public override SqlFragment GetIndexesQuery(ObjectName table)
    {
        return SqlFragment.Of(
            """
            SELECT i.name AS Name, CASE WHEN k.is_included_column = 0 THEN c.name END AS ColumnName,
                   CASE WHEN k.is_included_column = 1 THEN c.name END AS IncludedColumn, i.filter_definition AS Condition, i.is_unique AS IsUnique,
                   i.is_primary_key AS IsPrimaryKey, i.is_unique_constraint AS IsConstraint,
                   CAST(CASE WHEN (i.type = 2 OR i.is_primary_key = 1) AND i.has_filter = 0 AND i.is_disabled = 0 AND k.is_included_column = 0
                                  AND k.is_descending_key = 0 THEN 1 ELSE 0 END AS BIT) AS IsPlain
            FROM sys.indexes i
            JOIN sys.index_columns k ON k.object_id = i.object_id AND k.index_id = i.index_id
            JOIN sys.columns c ON c.object_id = k.object_id AND c.column_id = k.column_id
            WHERE i.index_id > 0 AND i.is_hypothetical = 0 AND i.object_id = 
            """,
            this.GetId(table),
            " ORDER BY i.name, k.is_included_column, k.key_ordinal, k.index_column_id");
    }

    private static string GetTypeName(string type)
    {
        return type.Split('(')[0];
    }

    private static int? GetLength(string type)
    {
        var parts = type.Split(Parentheses);

        return parts.Length > 1 && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var length) ? length : null;
    }

    private static bool IsText(string type)
    {
        return GetTypeName(type) is "NVARCHAR" or "NCHAR" or "VARCHAR" or "CHAR" or "TEXT" or "NTEXT";
    }

    private SqlFragment GetId(ObjectName name)
    {
        return SqlFragment.Of("OBJECT_ID(", SqlFragment.Parameter(this.Quote(name)), ")");
    }
}
