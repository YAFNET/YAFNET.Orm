// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

using YAF.Orm.Schemas;

namespace YAF.Orm.Sqlite;

/// <summary>
/// The SQL of SQLite for tables and views. An existing table can get and lose columns and indexes; for all other changes it has to be built again.
/// </summary>
internal sealed class SqliteSchema(SqliteDialect dialect) : SchemaDialect(dialect)
{
    /// <summary>
    /// The length of the longest text. It has no effect in SQLite.
    /// </summary>
    private const string MaxTextLength = "1000000";

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// The text after the first WHERE that does not belong to a text, a quoted name or a comment.
    /// </summary>
    private static readonly Regex IndexCondition = new(
        @"^(?>'[^']*'|""[^""]*""|`[^`]*`|\[[^\]]*\]|--[^\n]*|/\*.*?\*/|(?!WHERE(?![\w$]))[\w$]+|[^\w'""`\[])*WHERE(?<condition>.+)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline,
        RegexTimeout);

    /// <inheritdoc />
    public override bool HasSchemas => false;

    /// <inheritdoc />
    public override bool CanAlterTables => false;

    /// <inheritdoc />
    public override bool AddsForeignKeyWithColumn => true;

    /// <inheritdoc />
    public override string GetPrimaryKeyName(string table)
    {
        return table.ToUpperInvariant() + "_PK";
    }

    /// <inheritdoc />
    protected override string? GetColumnType(Type type)
    {
        if (type == typeof(Guid))
        {
            return "CHAR(36)";
        }

        if (type == typeof(byte[]))
        {
            return "BLOB";
        }

        return Type.GetTypeCode(type) switch
        {
            TypeCode.Int32 or TypeCode.Int64 or TypeCode.Boolean => "INTEGER",
            TypeCode.Decimal => "DECIMAL(38,10)",
            TypeCode.Double => "DOUBLE",
            TypeCode.DateTime => "VARCHAR(8000)",
            _ => null
        };
    }

    /// <inheritdoc />
    protected override string GetTextType(int? length, bool isMaxText)
    {
        return $"NVARCHAR({(isMaxText ? MaxTextLength : (length ?? 8000).ToString(CultureInfo.InvariantCulture))})";
    }

    /// <inheritdoc />
    public override ColumnInfo ReadColumn(ColumnRow row)
    {
        var length = Regex.Match(row.Type, @"(CHAR|TEXT)[A-Z ]*\(\s*([0-9]+)\s*\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout).Groups[2].Value;

        return base.ReadColumn(row) with
        {
            MaxLength = length is "" or MaxTextLength ? null : int.Parse(length, CultureInfo.InvariantCulture)
        };
    }

    /// <summary>
    /// Gets the condition of an index. SQLite only has the whole CREATE INDEX.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <returns>The condition without WHERE.</returns>
    public override string ReadIndexCondition(string text)
    {
        var match = IndexCondition.Match(text);

        return match.Success ? match.Groups["condition"].Value.Trim() : text;
    }

    /// <summary>
    /// Gets the SQL of a column. A primary key with one column has no NOT NULL, existing databases have it like this.
    /// </summary>
    /// <param name="column">The column.</param>
    /// <param name="isKey">True if the column is the whole primary key.</param>
    /// <returns>The SQL.</returns>
    protected override string DefineColumn(ColumnDefinition column, bool isKey)
    {
        var name = this.Dialect.QuoteName(column.Name);

        var collation = column.Collation == null ? string.Empty : " COLLATE " + column.Collation;

        if (!isKey)
        {
            return column.IsAutoIncrement
                ? throw new NotSupportedException($"The column {column.Name} can't have generated values, in SQLite only the primary key can.")
                : $"{name} {column.Type}{collation}{DefineNullAndDefault(column)}";
        }

        var value = column.Default == null ? string.Empty : " DEFAULT " + column.Default;

        return $"{name} {column.Type}{collation}{value} PRIMARY KEY{(column.IsAutoIncrement ? " AUTOINCREMENT" : string.Empty)}";
    }

    /// <summary>
    /// Gets the statement that adds a column, with its foreign key: it can't be added later.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="column">The column.</param>
    /// <param name="foreignKey">The foreign key of the column, or null.</param>
    /// <returns>The SQL.</returns>
    public override string AddColumn(ObjectName table, ColumnDefinition column, ForeignKeyDefinition? foreignKey)
    {
        var sql = base.AddColumn(table, column, foreignKey);

        return foreignKey == null ? sql : $"{sql} CONSTRAINT {this.Dialect.QuoteName(foreignKey.Name)} {this.DefineReference(foreignKey)}";
    }

    /// <summary>
    /// Checks if a column can be added. SQLite needs a default for a required one, but does not allow it together with a foreign key.
    /// </summary>
    /// <param name="column">The column.</param>
    /// <param name="foreignKey">Its foreign key, or null.</param>
    /// <returns>True if it can be added.</returns>
    public override bool CanAddColumn(ColumnDefinition column, ForeignKeyDefinition? foreignKey)
    {
        var hasDefault = column.Default != null || column.HasEmptyDefault;

        return !column.IsAutoIncrement && (column.IsNullable || hasDefault) && !(foreignKey != null && hasDefault);
    }

    /// <summary>
    /// Checks if a column can be deleted. SQLite does not allow it if a constraint has the column.
    /// </summary>
    /// <param name="column">The column.</param>
    /// <param name="table">The table in the database.</param>
    /// <returns>True if it can be deleted.</returns>
    public override bool CanDropColumn(ColumnInfo column, TableInfo table)
    {
        return !table.Constraints.Any(constraint => constraint.Columns.Contains(column.Name, this.NameComparer));
    }

    /// <inheritdoc />
    public override IReadOnlyList<string> AlterColumn(ObjectName table, ColumnDefinition column, ColumnInfo current)
    {
        throw NeedsNewTable("a column");
    }

    /// <inheritdoc />
    public override IReadOnlyList<string> AlterDefault(ObjectName table, ColumnDefinition column, ColumnInfo current)
    {
        throw NeedsNewTable("the default of a column");
    }

    /// <inheritdoc />
    public override string AddPrimaryKey(ObjectName table, KeyDefinition key)
    {
        throw NeedsNewTable("the primary key");
    }

    /// <inheritdoc />
    public override string AddUniqueConstraint(ObjectName table, KeyDefinition key)
    {
        throw NeedsNewTable("the constraints");
    }

    /// <inheritdoc />
    public override string AddForeignKey(ObjectName table, ForeignKeyDefinition key)
    {
        throw NeedsNewTable("the foreign keys");
    }

    /// <inheritdoc />
    public override string DropConstraint(ObjectName table, string name, ConstraintKind kind)
    {
        throw NeedsNewTable("the constraints");
    }

    /// <inheritdoc />
    public override string DropIndex(ObjectName table, IndexInfo index)
    {
        return index.IsPrimaryKey || index.IsConstraint
            ? throw NeedsNewTable("the constraints")
            : $"DROP INDEX {this.Dialect.QuoteName(index.Name)}";
    }

    /// <inheritdoc />
    public override ValueTask RebuildTableAsync(SchemaSession session, TableDefinition table, bool dropColumns)
    {
        return new SqliteTableRebuild(this.Dialect, this, session, table).RunAsync(dropColumns);
    }

    /// <inheritdoc />
    public override SqlFragment GetTablesQuery(string? schema)
    {
        return string.IsNullOrEmpty(schema)
            ? @"SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite\_%' ESCAPE '\' ORDER BY name"
            : throw new NotSupportedException("A table can't have a schema in SQLite.");
    }

    /// <inheritdoc />
    public override SqlFragment GetTableQuery(ObjectName table)
    {
        return SqlFragment.Of("SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = ", SqlFragment.Parameter(table.Name), " COLLATE NOCASE");
    }

    /// <inheritdoc />
    public override SqlFragment GetViewQuery(ObjectName view)
    {
        return SqlFragment.Of("SELECT 1 FROM sqlite_master WHERE type = 'view' AND name = ", SqlFragment.Parameter(view.Name), " COLLATE NOCASE");
    }

    /// <summary>
    /// Gets null: a function belongs to the application, not to the database.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <returns>Null.</returns>
    public override SqlFragment? GetFunctionsQuery(ObjectName function)
    {
        return null;
    }

    /// <inheritdoc />
    public override SqlFragment GetColumnsQuery(ObjectName table)
    {
        return SqlFragment.Of(
            """
            SELECT p.name AS Name, p.type AS DataType, p.type AS Type, p."notnull" = 0 AND p.pk = 0 AS IsNullable, p.dflt_value AS DefaultValue,
                   p.pk > 0 AND EXISTS (SELECT 1 FROM sqlite_master m WHERE m.type = 'table' AND m.sql LIKE '%AUTOINCREMENT%' AND m.name = 
            """,
            SqlFragment.Parameter(table.Name),
            " COLLATE NOCASE) AS IsAutoIncrement, p.hidden > 1 AS IsComputed FROM pragma_table_xinfo(",
            SqlFragment.Parameter(table.Name),
            ") p WHERE p.hidden <> 1 ORDER BY p.cid");
    }

    /// <summary>
    /// Gets a query for the constraints. SQLite does not report their names, and nothing about conditions.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <returns>The query.</returns>
    public override SqlFragment GetConstraintsQuery(ObjectName table)
    {
        var name = SqlFragment.Parameter(table.Name);

        return SqlFragment.Of(
            "SELECT 'p' AS Id, NULL AS Name, 'p' AS Kind, name AS ColumnName, pk AS Position FROM pragma_table_info(",
            name,
            ") WHERE pk > 0 UNION ALL SELECT 'u' || l.name, NULL, 'u', c.name, c.seqno FROM pragma_index_list(",
            name,
            ") l JOIN pragma_index_info(l.name) c WHERE l.origin = 'u' UNION ALL SELECT 'f' || id, NULL, 'f', \"from\", seq FROM pragma_foreign_key_list(",
            name,
            ") ORDER BY 1, 5");
    }

    /// <inheritdoc />
    public override SqlFragment GetForeignKeysQuery(ObjectName table)
    {
        return SqlFragment.Of(
            """
            SELECT CAST(f.id AS TEXT) AS Id, NULL AS Name, f."from" AS ColumnName, f."table" AS ReferencedTable,
                   COALESCE(f."to", (SELECT p.name FROM pragma_table_info(f."table") p WHERE p.pk = f.seq + 1)) AS ReferencedColumn, f.on_delete AS OnDelete,
                   f.on_update AS OnUpdate
            FROM pragma_foreign_key_list(
            """,
            SqlFragment.Parameter(table.Name),
            ") f ORDER BY f.id, f.seq");
    }

    /// <inheritdoc />
    public override SqlFragment GetIndexesQuery(ObjectName table)
    {
        return SqlFragment.Of(
            """
            SELECT l.name AS Name, c.name AS ColumnName, l."unique" AS IsUnique, l.origin = 'pk' AS IsPrimaryKey, l.origin = 'u' AS IsConstraint,
                   l.partial = 0 AND c."desc" = 0 AND c.name IS NOT NULL AS IsPlain,
                   EXISTS (SELECT 1 FROM sqlite_master m WHERE m.type = 'index' AND m.name = l.name AND m.sql LIKE '%COLLATE%') AS HasOwnCollation,
                   CASE WHEN l.partial = 1 THEN (SELECT m.sql FROM sqlite_master m WHERE m.type = 'index' AND m.name = l.name) END AS Condition
            FROM pragma_index_list(
            """,
            SqlFragment.Parameter(table.Name),
            ") l JOIN pragma_index_xinfo(l.name) c WHERE c.key = 1 ORDER BY l.name, c.seqno");
    }

    private static NotSupportedException NeedsNewTable(string part)
    {
        return new NotSupportedException($"SQLite can't change {part} of an existing table. RebuildTable creates the table again.");
    }
}
