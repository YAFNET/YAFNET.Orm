// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

using YAF.Orm.Schemas;

namespace YAF.Orm.MySql;

/// <summary>
/// The SQL of MySQL and MariaDB for tables and views. Both report some things in other forms: MySQL has no length for integers, and MariaDB
/// writes a default as SQL.
/// </summary>
internal sealed class MySqlSchema(MySqlDialect dialect) : SchemaDialect(dialect)
{
    private const string TextCollation = "utf8mb4_unicode_ci";

    /// <summary>
    /// A character that UTF-8 writes with four bytes: two surrogates in .NET.
    /// </summary>
    private static readonly Regex LongCharacter = new(@"\p{Cs}{2}", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(5));

    /// <summary>
    /// The texts and the quoted names in SQL.
    /// </summary>
    private static readonly Regex TextOrName = new(
        @"'(?:[^'\\]|\\.|'')*'|`(?:[^`]|``)*`",
        RegexOptions.CultureInvariant | RegexOptions.Singleline,
        TimeSpan.FromSeconds(5));

    /// <inheritdoc />
    public override int MaxNameLength => 64;

    /// <summary>
    /// Gets false: the server commits after every statement that changes the schema.
    /// </summary>
    public override bool HasTransactions => false;

    /// <inheritdoc />
    public override bool CanChangeAutoIncrement => true;

    /// <summary>
    /// Gets true: the rows get an empty text or 0. The long texts can't have a default.
    /// </summary>
    protected override bool FillsNewColumns => true;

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
            TypeCode.Int32 => "INT(11)",
            TypeCode.Int64 => "BIGINT(20)",
            TypeCode.Decimal => "DECIMAL(38,10)",
            TypeCode.Double => "DOUBLE",
            TypeCode.Boolean => "TINYINT(1)",
            TypeCode.DateTime => "DATETIME",
            _ => null
        };
    }

    /// <inheritdoc />
    protected override string GetTextType(int? length, bool isMaxText)
    {
        return isMaxText ? "LONGTEXT" : $"VARCHAR({(length ?? 255).ToString(CultureInfo.InvariantCulture)})";
    }

    /// <summary>
    /// Changes a type to the form that is compared. MySQL 8 reports integers without the length, it has no meaning for the values.
    /// </summary>
    /// <param name="type">The type in upper case.</param>
    /// <returns>The changed type.</returns>
    protected override string NormalizeType(string type)
    {
        return type switch
        {
            "INT" => "INT(11)",
            "BIGINT" => "BIGINT(20)",
            "SMALLINT" => "SMALLINT(6)",
            "TINYINT" => "TINYINT(4)",
            _ => type
        };
    }

    /// <summary>
    /// Gets the collation of the texts, it does not depend on the one of the database.
    /// </summary>
    /// <param name="type">The type of the column.</param>
    /// <returns>The collation, or null for a column without text.</returns>
    protected override string? GetCollation(string type)
    {
        return IsText(type) ? TextCollation : null;
    }

    /// <inheritdoc />
    protected override string FormatDefault(object value)
    {
        return value switch
        {
            DateTime date => $"'{date.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)}'",
            _ => base.FormatDefault(value)
        };
    }

    /// <summary>
    /// Gets the value of a default. The server reports ? for a character with four bytes like an emoji, so it is changed in the text of the
    /// model too.
    /// </summary>
    /// <param name="sql">The SQL of the default.</param>
    /// <returns>The value, or null for NULL.</returns>
    protected override string? ReadDefault(string sql)
    {
        return base.ReadDefault(sql) is { } value ? LongCharacter.Replace(value.Replace(@"\\", @"\"), "?") : null;
    }

    /// <inheritdoc />
    protected override string DefineColumn(ColumnDefinition column, bool isKey)
    {
        return $"{this.Dialect.QuoteName(column.Name)} {column.Type}{DefineCollation(column.Collation)}{DefineNullAndDefault(column)}"
               + $"{(column.IsAutoIncrement ? " AUTO_INCREMENT" : string.Empty)}{(isKey ? " PRIMARY KEY" : string.Empty)}";
    }

    /// <summary>
    /// Gets the indexes as a part of the table: one statement either creates everything or nothing.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <returns>The SQL of each index.</returns>
    protected override IEnumerable<string> DefineIndexes(TableDefinition table)
    {
        return table.Indexes.Select(this.DefineIndex);
    }

    private string DefineIndex(IndexDefinition index)
    {
        return $"{(index.IsUnique ? "UNIQUE " : string.Empty)}INDEX {this.Dialect.QuoteName(index.Name)} ({this.QuoteColumns(index.Columns)})";
    }

    /// <inheritdoc />
    public override IReadOnlyList<string> CreateTableStatements(TableDefinition table)
    {
        return [this.CreateTable(table, table.Name)];
    }

    /// <summary>
    /// Gets the statement that changes a column. It has to repeat everything the column has: MODIFY removes a default that is not written.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="column">The column as it should be.</param>
    /// <param name="current">The column as it is.</param>
    /// <returns>The statement.</returns>
    /// <exception cref="NotSupportedException">The column is a generated one. The server does not report its expression in a form that can be used
    /// again.</exception>
    public override IReadOnlyList<string> AlterColumn(ObjectName table, ColumnDefinition column, ColumnInfo current)
    {
        if (current.IsComputed)
        {
            throw new NotSupportedException(
                $"The column {table}.{current.Name} is calculated by the database, its expression would be lost. Change it with ALTER TABLE and the expression.");
        }

        if (this.HasUnknownDefault(column, current))
        {
            throw new NotSupportedException(
                $"The default {current.Default} of {table}.{current.Name} can have lost characters: the server reports ? for an emoji. Change the column with ALTER TABLE and its default.");
        }

        // DEFAULT NULL is reported for every column that can be NULL and has no default
        var hasDefault = current.Default != null && this.ReadDefault(current.Default) != null && !column.IsAutoIncrement;
        var known = HasReplacement(current) ? column.Default : current.Default;
        var changed = column with
        {
            Default = hasDefault ? known : null,
            Collation = column.Collation ?? (IsText(column.Type) ? current.Collation : null)
        };
        var action = column.Name == current.Name ? "MODIFY" : $"CHANGE {this.Dialect.QuoteName(current.Name)}";

        var options = current.Options == null ? string.Empty : " " + this.RenameColumn(current.Options, current.Name, column.Name);

        return [$"ALTER TABLE {this.Quote(table)} {action} {this.DefineColumn(changed, false)}{options}"];
    }

    /// <summary>
    /// Checks if the column can be changed. The server does not change the type of a column with a foreign key, and the expression of a generated
    /// column or a default with an emoji would be lost.
    /// </summary>
    /// <param name="column">The column as it should be.</param>
    /// <param name="current">The column as it is.</param>
    /// <param name="table">The table in the database.</param>
    /// <returns>True if it can be changed.</returns>
    public override bool CanAlterColumn(ColumnDefinition column, ColumnInfo current, TableInfo table)
    {
        return !current.IsComputed
               && !this.HasUnknownDefault(column, current)
               && !table.ForeignKeys.Any(key => key.Columns.Contains(current.Name, this.NameComparer))
               && (!column.IsAutoIncrement || table.Indexes.Any(index => this.NameComparer.Equals(index.Columns.FirstOrDefault(), current.Name)));
    }

    /// <summary>
    /// Checks if a column can be added. One with generated values has to belong to a key.
    /// </summary>
    /// <param name="column">The column.</param>
    /// <param name="foreignKey">Its foreign key, or null.</param>
    /// <returns>True if it can be added.</returns>
    public override bool CanAddColumn(ColumnDefinition column, ForeignKeyDefinition? foreignKey)
    {
        return !column.IsAutoIncrement;
    }

    /// <inheritdoc />
    public override string DropConstraint(ObjectName table, string name, ConstraintKind kind)
    {
        var constraint = kind switch
        {
            ConstraintKind.PrimaryKey => "PRIMARY KEY",
            ConstraintKind.Unique => "INDEX " + this.Dialect.QuoteName(name),
            ConstraintKind.ForeignKey => "FOREIGN KEY " + this.Dialect.QuoteName(name),
            _ => "CONSTRAINT " + this.Dialect.QuoteName(name)
        };

        return $"ALTER TABLE {this.Quote(table)} DROP {constraint}";
    }

    /// <summary>
    /// Gets the statement that replaces the primary key. It has to be one statement: a foreign key can need the index of the key.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="key">The new key.</param>
    /// <param name="currentName">The name of the old key, it is always PRIMARY.</param>
    /// <returns>The statement.</returns>
    public override IReadOnlyList<string> AlterPrimaryKey(ObjectName table, KeyDefinition key, string currentName)
    {
        return [$"{this.DropConstraint(table, currentName, ConstraintKind.PrimaryKey)}, ADD {this.DefinePrimaryKey(key)}"];
    }

    /// <summary>
    /// Gets the statement that deletes a foreign key, and the index the server has created for it. If another key needs the index, it stays.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="name">The name of the key.</param>
    /// <param name="current">The table in the database.</param>
    /// <returns>The SQL.</returns>
    public override string DropForeignKey(ObjectName table, string name, TableInfo current)
    {
        var sql = this.DropConstraint(table, name, ConstraintKind.ForeignKey);
        var column = current.ForeignKeys.FirstOrDefault(key => this.NameComparer.Equals(key.Name, name))?.Columns[0];
        var isShared = current.ForeignKeys.Any(key => !this.NameComparer.Equals(key.Name, name) && this.NameComparer.Equals(key.Columns[0], column));
        var hasIndex = current.Indexes.Any(index => !index.IsUnique && this.NameComparer.Equals(index.Name, name));

        return hasIndex && !isShared ? $"{sql}, DROP INDEX {this.Dialect.QuoteName(name)}" : sql;
    }

    /// <inheritdoc />
    public override string DropIndex(ObjectName table, IndexInfo index)
    {
        return this.DropConstraint(table, index.Name, index.IsPrimaryKey ? ConstraintKind.PrimaryKey : ConstraintKind.Unique);
    }

    /// <summary>
    /// Gets the statement that replaces an index. It has to be one statement: a foreign key can need the index.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="index">The new index.</param>
    /// <param name="current">The index in the database.</param>
    /// <returns>The statement.</returns>
    public override IReadOnlyList<string> ReplaceIndex(ObjectName table, IndexDefinition index, IndexInfo current)
    {
        return [$"{this.DropIndex(table, current)}, ADD {this.DefineIndex(index)}"];
    }

    /// <inheritdoc />
    public override SqlFragment GetTablesQuery(string? schema)
    {
        return SqlFragment.Of(
            "SELECT TABLE_NAME FROM information_schema.TABLES WHERE TABLE_TYPE = 'BASE TABLE' AND TABLE_SCHEMA = ",
            GetDatabase(schema),
            " ORDER BY TABLE_NAME");
    }

    /// <inheritdoc />
    public override SqlFragment GetTableQuery(ObjectName table)
    {
        return SqlFragment.Of("SELECT 1 FROM information_schema.TABLES WHERE TABLE_TYPE = 'BASE TABLE' AND ", Filter("TABLE_SCHEMA", "TABLE_NAME", table));
    }

    /// <inheritdoc />
    public override SqlFragment GetViewQuery(ObjectName view)
    {
        return SqlFragment.Of("SELECT 1 FROM information_schema.TABLES WHERE TABLE_TYPE = 'VIEW' AND ", Filter("TABLE_SCHEMA", "TABLE_NAME", view));
    }

    /// <inheritdoc />
    public override SqlFragment GetFunctionsQuery(ObjectName function)
    {
        return SqlFragment.Of(
            "SELECT CONCAT('`', REPLACE(ROUTINE_SCHEMA, '`', '``'), '`.`', REPLACE(ROUTINE_NAME, '`', '``'), '`') FROM information_schema.ROUTINES "
            + "WHERE ROUTINE_TYPE = 'FUNCTION' AND ",
            Filter("ROUTINE_SCHEMA", "ROUTINE_NAME", function));
    }

    /// <summary>
    /// Gets a query for the columns. Only MariaDB has a CHECK that belongs to a column and is lost if a statement does not repeat it. MySQL takes the
    /// parts for it as comments, it does not have the column LEVEL.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <returns>The query.</returns>
    public override SqlFragment GetColumnsQuery(ObjectName table)
    {
        return SqlFragment.Of(
            """
            SELECT COLUMN_NAME AS Name, DATA_TYPE AS DataType, COLUMN_TYPE AS Type,
                   CASE WHEN DATA_TYPE IN ('varchar', 'char') THEN CHARACTER_MAXIMUM_LENGTH END AS MaxLength,
                   CASE WHEN IS_NULLABLE = 'YES' THEN 1 ELSE 0 END AS IsNullable,
                   CASE WHEN COLUMN_DEFAULT IS NULL OR VERSION() LIKE '%MariaDB%' THEN COLUMN_DEFAULT
                        WHEN EXTRA LIKE '%DEFAULT_GENERATED%' AND COLUMN_DEFAULT NOT LIKE 'CURRENT_TIMESTAMP%'
                            THEN CONCAT('(', REPLACE(REPLACE(REPLACE(COLUMN_DEFAULT, REPEAT(CHAR(92), 2), CHAR(1)), CONCAT(CHAR(92), ''''), ''''), CHAR(1), CHAR(92)), ')')
                        WHEN COLUMN_DEFAULT LIKE 'CURRENT_TIMESTAMP%' OR DATA_TYPE IN ('int', 'bigint', 'smallint', 'mediumint', 'tinyint', 'decimal', 'double', 'float', 'bit')
                            THEN COLUMN_DEFAULT
                        ELSE CONCAT('''', REPLACE(REPLACE(COLUMN_DEFAULT, CHAR(92), REPEAT(CHAR(92), 2)), '''', ''''''), '''') END AS DefaultValue,
                   CASE WHEN EXTRA LIKE '%auto_increment%' THEN 1 ELSE 0 END AS IsAutoIncrement, COLLATION_NAME AS CollationName,
                   NULLIF(CONCAT(
                       CASE WHEN LOCATE('on update', LOWER(EXTRA)) > 0 THEN SUBSTRING(EXTRA, LOCATE('on update', LOWER(EXTRA))) ELSE '' END,
                       CASE WHEN COLUMN_COMMENT <> ''
                            THEN CONCAT(' COMMENT ''', REPLACE(REPLACE(COLUMN_COMMENT, CHAR(92), REPEAT(CHAR(92), 2)), '''', ''''''), '''') ELSE '' END
                       /*M!100510 , COALESCE(CONCAT(' CHECK (', k.CHECK_CLAUSE, ')'), '') */), '') AS Options,
                   CASE WHEN EXTRA LIKE '%VIRTUAL GENERATED%' OR EXTRA LIKE '%STORED GENERATED%' OR EXTRA LIKE '%PERSISTENT%' THEN 1 ELSE 0 END AS IsComputed
            FROM information_schema.COLUMNS c
            /*M!100510 LEFT JOIN information_schema.CHECK_CONSTRAINTS k ON k.CONSTRAINT_SCHEMA = c.TABLE_SCHEMA AND k.TABLE_NAME = c.TABLE_NAME
                AND k.CONSTRAINT_NAME = c.COLUMN_NAME AND k.LEVEL = 'Column' */
            WHERE 
            """,
            Filter("c.TABLE_SCHEMA", "c.TABLE_NAME", table),
            " ORDER BY ORDINAL_POSITION");
    }

    /// <summary>
    /// Gets a query for the constraints. A foreign key and a unique index can have the same name, so their columns are taken by the kind.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <returns>The query.</returns>
    public override SqlFragment GetConstraintsQuery(ObjectName table)
    {
        return SqlFragment.Of(
            """
            SELECT CONCAT(c.CONSTRAINT_TYPE, ' ', c.CONSTRAINT_NAME) AS Id, c.CONSTRAINT_NAME AS Name,
                   CASE c.CONSTRAINT_TYPE WHEN 'PRIMARY KEY' THEN 'p' WHEN 'UNIQUE' THEN 'u' WHEN 'FOREIGN KEY' THEN 'f' ELSE 'c' END AS Kind,
                   k.COLUMN_NAME AS ColumnName
            FROM information_schema.TABLE_CONSTRAINTS c
            LEFT JOIN information_schema.KEY_COLUMN_USAGE k
                ON k.TABLE_SCHEMA = c.TABLE_SCHEMA AND k.TABLE_NAME = c.TABLE_NAME AND k.CONSTRAINT_NAME = c.CONSTRAINT_NAME
                AND (k.REFERENCED_TABLE_NAME IS NOT NULL) = (c.CONSTRAINT_TYPE = 'FOREIGN KEY')
            WHERE 
            """,
            Filter("c.TABLE_SCHEMA", "c.TABLE_NAME", table),
            " ORDER BY c.CONSTRAINT_NAME, c.CONSTRAINT_TYPE, k.ORDINAL_POSITION");
    }

    /// <inheritdoc />
    public override SqlFragment GetForeignKeysQuery(ObjectName table)
    {
        return SqlFragment.Of(
            """
            SELECT k.CONSTRAINT_NAME AS Id, k.CONSTRAINT_NAME AS Name, k.COLUMN_NAME AS ColumnName, k.REFERENCED_TABLE_SCHEMA AS ReferencedSchema,
                   k.REFERENCED_TABLE_NAME AS ReferencedTable, k.REFERENCED_COLUMN_NAME AS ReferencedColumn, r.DELETE_RULE AS OnDelete,
                   r.UPDATE_RULE AS OnUpdate
            FROM information_schema.KEY_COLUMN_USAGE k
            JOIN information_schema.REFERENTIAL_CONSTRAINTS r
                ON r.CONSTRAINT_SCHEMA = k.CONSTRAINT_SCHEMA AND r.TABLE_NAME = k.TABLE_NAME AND r.CONSTRAINT_NAME = k.CONSTRAINT_NAME
            WHERE k.REFERENCED_TABLE_NAME IS NOT NULL AND 
            """,
            Filter("k.TABLE_SCHEMA", "k.TABLE_NAME", table),
            " ORDER BY k.CONSTRAINT_NAME, k.ORDINAL_POSITION");
    }

    /// <summary>
    /// Gets a query for the indexes. A unique constraint is the same as a unique index here, only its name tells the difference. The index the
    /// server creates for a foreign key has the name of the key.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <returns>The query.</returns>
    public override SqlFragment GetIndexesQuery(ObjectName table)
    {
        return SqlFragment.Of(
            """
            SELECT s.INDEX_NAME AS Name, s.COLUMN_NAME AS ColumnName, CASE WHEN s.NON_UNIQUE = 0 THEN 1 ELSE 0 END AS IsUnique,
                   CASE WHEN s.INDEX_NAME = 'PRIMARY' THEN 1 ELSE 0 END AS IsPrimaryKey,
                   CASE WHEN (s.NON_UNIQUE = 0 AND UPPER(LEFT(s.INDEX_NAME, 3)) = 'UC_') OR EXISTS (
                       SELECT 1 FROM information_schema.REFERENTIAL_CONSTRAINTS r
                       WHERE r.CONSTRAINT_SCHEMA = s.TABLE_SCHEMA AND r.TABLE_NAME = s.TABLE_NAME AND r.CONSTRAINT_NAME = s.INDEX_NAME)
                       THEN 1 ELSE 0 END AS IsConstraint,
                   CASE WHEN s.SUB_PART IS NULL AND s.INDEX_TYPE = 'BTREE' AND s.COLLATION = 'A' THEN 1 ELSE 0 END AS IsPlain
            FROM information_schema.STATISTICS s
            WHERE 
            """,
            Filter("s.TABLE_SCHEMA", "s.TABLE_NAME", table),
            " ORDER BY s.INDEX_NAME, s.SEQ_IN_INDEX");
    }

    /// <summary>
    /// Changes the name of a column in a CHECK. A text can contain the same characters.
    /// </summary>
    private string RenameColumn(string options, string oldName, string newName)
    {
        var name = this.Dialect.QuoteName(oldName);

        return TextOrName.Replace(options, match => this.NameComparer.Equals(match.Value, name) ? this.Dialect.QuoteName(newName) : match.Value);
    }

    private static bool HasReplacement(ColumnInfo current)
    {
        return current.Default?.Contains("?") == true;
    }

    /// <summary>
    /// Checks if the default can have a character the server does not report, and the model does not have the same default.
    /// </summary>
    private bool HasUnknownDefault(ColumnDefinition column, ColumnInfo current)
    {
        return HasReplacement(current) && (column.Default == null || this.ReadDefault(column.Default) != this.ReadDefault(current.Default!));
    }

    private static bool IsText(string type)
    {
        return type.StartsWith("VARCHAR", StringComparison.Ordinal)
               || type.StartsWith("CHAR", StringComparison.Ordinal)
               || type.EndsWith("TEXT", StringComparison.Ordinal);
    }

    /// <summary>
    /// Gets the SQL of a collation. The character set is the first part of its name.
    /// </summary>
    private static string DefineCollation(string? collation)
    {
        return collation == null ? string.Empty : $" CHARACTER SET {collation.Split('_')[0]} COLLATE {collation}";
    }

    private static SqlFragment GetDatabase(string? schema)
    {
        return string.IsNullOrEmpty(schema) ? "DATABASE()" : SqlFragment.Parameter(schema);
    }

    private static SqlFragment Filter(string schemaColumn, string nameColumn, ObjectName name)
    {
        return SqlFragment.Of(schemaColumn, " = ", GetDatabase(name.Schema), " AND ", nameColumn, " = ", SqlFragment.Parameter(name.Name));
    }
}
