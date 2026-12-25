// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

using YAF.Orm.Schemas;

namespace YAF.Orm.PostgreSQL;

/// <summary>
/// The SQL of PostgreSQL for tables and views.
/// </summary>
internal sealed class PostgreSqlSchema(PostgreSqlDialect dialect) : SchemaDialect(dialect)
{
    private static readonly Regex Conversion = new(
        @"^(?<value>.+?)(::[a-z_""][a-z0-9_"" .]*(\([0-9,]+\)[a-z ]*)?(\[\])?)+$",
        RegexOptions.CultureInvariant | RegexOptions.Singleline,
        TimeSpan.FromSeconds(5));

    /// <summary>
    /// Gets the comparer for names. They are always quoted, so upper and lower case are different names.
    /// </summary>
    public override StringComparer NameComparer => StringComparer.Ordinal;

    /// <inheritdoc />
    public override int MaxNameLength => 63;

    /// <summary>
    /// Gets the length of a name in bytes.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The length.</returns>
    public override int MeasureName(string name)
    {
        return Encoding.UTF8.GetByteCount(name);
    }

    /// <inheritdoc />
    public override string GetPrimaryKeyName(string table)
    {
        return table.ToLowerInvariant() + "_pkey";
    }

    /// <summary>
    /// Gets the name of a unique constraint. It is lower case, existing databases have it without quotes.
    /// </summary>
    /// <param name="table">The name of the table.</param>
    /// <param name="properties">The names of the properties.</param>
    /// <returns>The name.</returns>
    public override string GetUniqueConstraintName(string table, IEnumerable<string> properties)
    {
        return base.GetUniqueConstraintName(table, properties).ToLowerInvariant();
    }

    /// <inheritdoc />
    protected override string? GetColumnType(Type type)
    {
        if (type == typeof(Guid))
        {
            return "UUID";
        }

        if (type == typeof(byte[]))
        {
            return "BYTEA";
        }

        return Type.GetTypeCode(type) switch
        {
            TypeCode.Int32 => "INTEGER",
            TypeCode.Int64 => "BIGINT",
            TypeCode.Decimal => "NUMERIC(38,10)",
            TypeCode.Double => "DOUBLE PRECISION",
            TypeCode.Boolean => "BOOLEAN",
            TypeCode.DateTime => "TIMESTAMP WITHOUT TIME ZONE",
            _ => null
        };
    }

    /// <inheritdoc />
    protected override string GetTextType(int? length, bool isMaxText)
    {
        return isMaxText || length == null ? "TEXT" : $"CHARACTER VARYING({length.Value.ToString(CultureInfo.InvariantCulture)})";
    }

    /// <summary>
    /// Writes a default value. Dates, GUIDs and bytes are plain texts, the server adds the conversion.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The SQL.</returns>
    protected override string FormatDefault(object value)
    {
        return value switch
        {
            DateTime date => $"'{date.ToString("yyyy-MM-dd HH:mm:ss.FFFFFF", CultureInfo.InvariantCulture)}'",
            Guid guid => $"'{guid:D}'",
            byte[] => base.FormatDefault(value).Substring("BYTEA ".Length),
            _ => base.FormatDefault(value)
        };
    }

    /// <summary>
    /// Reads a default. The server reports a text as 'a'::character varying.
    /// </summary>
    /// <param name="sql">The SQL of the default.</param>
    /// <returns>The value.</returns>
    protected override string? ReadDefault(string sql)
    {
        var match = Conversion.Match(sql);
        var value = base.ReadDefault(match.Success ? match.Groups["value"].Value : sql);

        return value is "TRUE" or "FALSE" ? value.ToLowerInvariant() : value;
    }

    /// <inheritdoc />
    protected override string DefineColumn(ColumnDefinition column, bool isKey)
    {
        var serial = column.Type == "BIGINT" ? "BIGSERIAL" : "SERIAL";
        var type = column.IsAutoIncrement ? serial : column.Type;

        return $"{this.Dialect.QuoteName(column.Name)} {type}{DefineNullAndDefault(column)}{(isKey ? " PRIMARY KEY" : string.Empty)}";
    }

    /// <summary>
    /// Gets the statements that change a column. The server converts the values like in an INSERT: it reports an error for a text that is too long
    /// and for types that do not fit.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="column">The column as it should be.</param>
    /// <param name="current">The column as it is.</param>
    /// <returns>The statements.</returns>
    public override IReadOnlyList<string> AlterColumn(ObjectName table, ColumnDefinition column, ColumnInfo current)
    {
        var name = this.Dialect.QuoteName(column.Name);
        var statements = new List<string>();
        var actions = new List<string>();

        if (current.Name != column.Name)
        {
            statements.Add($"ALTER TABLE {this.Quote(table)} RENAME COLUMN {this.Dialect.QuoteName(current.Name)} TO {name}");
        }

        if (column.Type != current.Type)
        {
            var isText = column.Type == "TEXT" || column.Type.StartsWith("CHARACTER", StringComparison.Ordinal);
            actions.Add($"ALTER COLUMN {name} TYPE {column.Type}{(isText && current.Collation != null ? " COLLATE " + current.Collation : string.Empty)}");
        }

        if (column.IsNullable != current.IsNullable)
        {
            actions.Add($"ALTER COLUMN {name} {(column.IsNullable ? "DROP" : "SET")} NOT NULL");
        }

        if (actions.Count > 0)
        {
            statements.Add($"ALTER TABLE {this.Quote(table)} {string.Join(", ", actions)}");
        }

        // the sequence of an int would end at 2147483647; the server changes the one of an identity itself
        if (column is { IsAutoIncrement: true, Type: "BIGINT" } && current.Type != column.Type && current.Options != null)
        {
            statements.Add($"ALTER SEQUENCE {current.Options} AS BIGINT");
        }

        return statements;
    }

    /// <inheritdoc />
    public override string DropIndex(ObjectName table, IndexInfo index)
    {
        if (!index.IsPrimaryKey && !index.IsConstraint)
        {
            return $"DROP INDEX {this.Quote(new ObjectName(table.Schema, index.Name))}";
        }

        return this.DropConstraint(table, index.Name, index.IsPrimaryKey ? ConstraintKind.PrimaryKey : ConstraintKind.Unique);
    }

    /// <inheritdoc />
    public override SqlFragment GetTablesQuery(string? schema)
    {
        return SqlFragment.Of(
            "SELECT c.relname FROM pg_catalog.pg_class c JOIN pg_catalog.pg_namespace n ON n.oid = c.relnamespace WHERE c.relkind IN ('r', 'p') AND n.nspname = ",
            GetSchema(schema),
            " ORDER BY c.relname");
    }

    /// <inheritdoc />
    public override SqlFragment GetTableQuery(ObjectName table)
    {
        return SqlFragment.Of("SELECT 1 FROM pg_catalog.pg_class WHERE relkind IN ('r', 'p') AND oid = ", this.GetId(table));
    }

    /// <inheritdoc />
    public override SqlFragment GetViewQuery(ObjectName view)
    {
        return SqlFragment.Of("SELECT 1 FROM pg_catalog.pg_class WHERE relkind = 'v' AND oid = ", this.GetId(view));
    }

    /// <summary>
    /// Gets a query for all functions with the name, they have their parameters as a part of it.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <returns>The query.</returns>
    public override SqlFragment GetFunctionsQuery(ObjectName function)
    {
        return SqlFragment.Of(
            "SELECT quote_ident(n.nspname) || '.' || quote_ident(p.proname) || '(' || pg_get_function_identity_arguments(p.oid) || ')' "
            + "FROM pg_catalog.pg_proc p JOIN pg_catalog.pg_namespace n ON n.oid = p.pronamespace WHERE p.prokind = 'f' AND n.nspname = ",
            GetSchema(function.Schema),
            " AND p.proname = ",
            SqlFragment.Parameter(function.Name));
    }

    /// <inheritdoc />
    public override SqlFragment GetColumnsQuery(ObjectName table)
    {
        return SqlFragment.Of(
            """
            SELECT a.attname AS "Name", format_type(a.atttypid, NULL) AS "DataType", format_type(a.atttypid, a.atttypmod) AS "Type",
                   CASE WHEN a.atttypid IN ('varchar'::regtype, 'bpchar'::regtype) AND a.atttypmod > 4 THEN a.atttypmod - 4 END AS "MaxLength",
                   NOT a.attnotnull AS "IsNullable", pg_get_expr(d.adbin, d.adrelid) AS "DefaultValue",
                   a.attidentity <> '' OR COALESCE(pg_get_expr(d.adbin, d.adrelid) LIKE 'nextval(%', FALSE) AS "IsAutoIncrement",
                   CASE WHEN a.attcollation <> t.typcollation THEN quote_ident(n.nspname) || '.' || quote_ident(c.collname) END AS "CollationName",
                   REPLACE(SUBSTRING(pg_get_expr(d.adbin, d.adrelid) FROM '^nextval\(''(.+)''::regclass\)$'), '''''', '''') AS "Options"
            FROM pg_catalog.pg_attribute a
            JOIN pg_catalog.pg_type t ON t.oid = a.atttypid
            LEFT JOIN pg_catalog.pg_attrdef d ON d.adrelid = a.attrelid AND d.adnum = a.attnum
            LEFT JOIN pg_catalog.pg_collation c ON c.oid = a.attcollation
            LEFT JOIN pg_catalog.pg_namespace n ON n.oid = c.collnamespace
            WHERE a.attnum > 0 AND NOT a.attisdropped AND a.attrelid = 
            """,
            this.GetId(table),
            " ORDER BY a.attnum");
    }

    /// <summary>
    /// Gets a query for the constraints. Since PostgreSQL 18 NOT NULL is also one, it is a property of the column here.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <returns>The query.</returns>
    public override SqlFragment GetConstraintsQuery(ObjectName table)
    {
        return SqlFragment.Of(
            """
            SELECT c.oid::text AS "Id", c.conname AS "Name", c.contype::text AS "Kind", a.attname AS "ColumnName"
            FROM pg_catalog.pg_constraint c
            LEFT JOIN LATERAL unnest(c.conkey) WITH ORDINALITY k (attnum, position) ON TRUE
            LEFT JOIN pg_catalog.pg_attribute a ON a.attrelid = c.conrelid AND a.attnum = k.attnum
            WHERE c.contype IN ('p', 'u', 'f', 'c') AND c.conrelid = 
            """,
            this.GetId(table),
            " ORDER BY c.conname, k.position");
    }

    /// <inheritdoc />
    public override SqlFragment GetForeignKeysQuery(ObjectName table)
    {
        return SqlFragment.Of(
            """
            SELECT c.oid::text AS "Id", c.conname AS "Name", a.attname AS "ColumnName", n.nspname AS "ReferencedSchema", t.relname AS "ReferencedTable",
                   r.attname AS "ReferencedColumn",
                   CASE c.confdeltype WHEN 'c' THEN 'CASCADE' WHEN 'n' THEN 'SET NULL' WHEN 'd' THEN 'SET DEFAULT' ELSE 'NO ACTION' END AS "OnDelete",
                   CASE c.confupdtype WHEN 'c' THEN 'CASCADE' WHEN 'n' THEN 'SET NULL' WHEN 'd' THEN 'SET DEFAULT' ELSE 'NO ACTION' END AS "OnUpdate"
            FROM pg_catalog.pg_constraint c
            CROSS JOIN LATERAL unnest(c.conkey, c.confkey) WITH ORDINALITY k (attnum, refnum, position)
            JOIN pg_catalog.pg_attribute a ON a.attrelid = c.conrelid AND a.attnum = k.attnum
            JOIN pg_catalog.pg_class t ON t.oid = c.confrelid
            JOIN pg_catalog.pg_namespace n ON n.oid = t.relnamespace
            JOIN pg_catalog.pg_attribute r ON r.attrelid = c.confrelid AND r.attnum = k.refnum
            WHERE c.contype = 'f' AND c.conrelid = 
            """,
            this.GetId(table),
            " ORDER BY c.conname, k.position");
    }

    /// <summary>
    /// Gets a query for the indexes. An index with another class of operators than the usual one is a special one, for example for LIKE.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <returns>The query.</returns>
    public override SqlFragment GetIndexesQuery(ObjectName table)
    {
        return SqlFragment.Of(
            """
            SELECT c.relname AS "Name", CASE WHEN k.position <= i.indnkeyatts THEN a.attname END AS "ColumnName",
                   CASE WHEN k.position > i.indnkeyatts THEN a.attname END AS "IncludedColumn", pg_get_expr(i.indpred, i.indrelid) AS "Condition",
                   i.indisunique AS "IsUnique",
                   i.indisprimary AS "IsPrimaryKey",
                   EXISTS (SELECT 1 FROM pg_catalog.pg_constraint x WHERE x.conindid = i.indexrelid AND x.contype IN ('u', 'x')) AS "IsConstraint",
                   i.indpred IS NULL AND m.amname = 'btree' AND k.position <= i.indnkeyatts AND COALESCE(k.options = 0, FALSE)
                       AND COALESCE(o.opcdefault, FALSE) AS "IsPlain",
                   COALESCE(k.collid <> a.attcollation, FALSE) AS "HasOwnCollation"
            FROM pg_catalog.pg_index i
            JOIN pg_catalog.pg_class c ON c.oid = i.indexrelid
            JOIN pg_catalog.pg_am m ON m.oid = c.relam
            CROSS JOIN LATERAL unnest(i.indkey::int2[], i.indclass::oid[], i.indoption::int2[], i.indcollation::oid[])
                WITH ORDINALITY k (attnum, class, options, collid, position)
            LEFT JOIN pg_catalog.pg_attribute a ON a.attrelid = i.indrelid AND a.attnum = k.attnum AND k.attnum > 0
            LEFT JOIN pg_catalog.pg_opclass o ON o.oid = k.class
            WHERE i.indrelid = 
            """,
            this.GetId(table),
            " ORDER BY c.relname, k.position");
    }

    private static SqlFragment GetSchema(string? schema)
    {
        return string.IsNullOrEmpty(schema) ? "current_schema()" : SqlFragment.Parameter(schema);
    }

    private SqlFragment GetId(ObjectName name)
    {
        return SqlFragment.Of("to_regclass(", SqlFragment.Parameter(this.Quote(name)), ")");
    }
}
