// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Text.RegularExpressions;

namespace SlimRow.Tests;

internal sealed class SqlServerCatalogText(DbConnection connection) : CatalogText(connection)
{
    public override IReadOnlyDictionary<string, List<string>> Read()
    {
        return new Dictionary<string, List<string>>
        {
            ["columns"] = this.ReadSection(
                """
                SELECT t.name, c.name, TYPE_NAME(c.user_type_id), c.max_length, c.precision, c.scale, c.is_nullable, c.is_identity,
                       CASE WHEN d.is_system_named = 1 THEN 'DF__(generated)' ELSE d.name END, d.definition
                FROM sys.tables t JOIN sys.columns c ON c.object_id = t.object_id LEFT JOIN sys.default_constraints d ON d.object_id = c.default_object_id
                """),
            ["foreign keys"] = this.ReadSection(
                """
                SELECT OBJECT_NAME(f.parent_object_id), f.name, COL_NAME(k.parent_object_id, k.parent_column_id), OBJECT_NAME(f.referenced_object_id),
                       COL_NAME(k.referenced_object_id, k.referenced_column_id), f.delete_referential_action_desc
                FROM sys.foreign_keys f JOIN sys.foreign_key_columns k ON k.constraint_object_id = f.object_id
                """),
            ["indexes"] = this.ReadSection(
                """
                SELECT o.name, CASE WHEN k.is_system_named = 1 THEN 'PK__(generated)' ELSE i.name END, i.type_desc, i.is_unique, i.is_primary_key,
                       i.is_unique_constraint, CASE WHEN k.object_id IS NULL THEN '-' WHEN k.is_system_named = 1 THEN 'True' ELSE 'False' END,
                       COL_NAME(c.object_id, c.column_id)
                FROM sys.indexes i JOIN sys.objects o ON o.object_id = i.object_id AND o.type IN ('U', 'V')
                JOIN sys.index_columns c ON c.object_id = i.object_id AND c.index_id = i.index_id
                LEFT JOIN sys.key_constraints k ON k.parent_object_id = i.object_id AND k.unique_index_id = i.index_id
                WHERE i.type > 0 ORDER BY o.name, i.name, c.key_ordinal
                """)
        };
    }
}

internal sealed class PostgreSqlCatalogText(DbConnection connection) : CatalogText(connection)
{
    public override IReadOnlyDictionary<string, List<string>> Read()
    {
        return new Dictionary<string, List<string>>
        {
            ["columns"] = this.ReadSection(
                """
                SELECT c.relname, a.attname, format_type(a.atttypid, a.atttypmod), a.attnotnull, pg_get_expr(d.adbin, d.adrelid)
                FROM pg_class c JOIN pg_attribute a ON a.attrelid = c.oid AND a.attnum > 0 AND NOT a.attisdropped
                LEFT JOIN pg_attrdef d ON d.adrelid = c.oid AND d.adnum = a.attnum
                WHERE c.relkind = 'r' AND c.relnamespace = 'public'::regnamespace
                """),
            ["constraints"] = this.ReadSection(
                """
                SELECT conrelid::regclass::text, conname, contype::text, pg_get_constraintdef(oid) FROM pg_constraint
                WHERE connamespace = 'public'::regnamespace AND contype <> 'n'
                """),
            ["indexes"] = this.ReadSection("SELECT tablename, indexname, indexdef FROM pg_indexes WHERE schemaname = 'public'")
        };
    }
}

/// <summary>
/// The catalog of MySQL and MariaDB. The files have the form of MariaDB.
/// </summary>
internal sealed class MySqlCatalogText(DbConnection connection) : CatalogText(connection)
{
    public override IReadOnlyDictionary<string, List<string>> Read()
    {
        return new Dictionary<string, List<string>>
        {
            ["columns"] = this.ReadSection(
                """
                SELECT TABLE_NAME, COLUMN_NAME, COLUMN_TYPE, IS_NULLABLE, COLUMN_DEFAULT, EXTRA, COLLATION_NAME
                FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE()
                """),
            ["foreign keys"] = this.ReadSection(
                """
                SELECT k.TABLE_NAME, k.CONSTRAINT_NAME, k.COLUMN_NAME, k.REFERENCED_TABLE_NAME, k.REFERENCED_COLUMN_NAME, r.DELETE_RULE
                FROM information_schema.KEY_COLUMN_USAGE k
                JOIN information_schema.REFERENTIAL_CONSTRAINTS r ON r.CONSTRAINT_SCHEMA = k.TABLE_SCHEMA AND r.CONSTRAINT_NAME = k.CONSTRAINT_NAME
                WHERE k.TABLE_SCHEMA = DATABASE()
                """),
            ["indexes"] = this.ReadSection(
                """
                SELECT TABLE_NAME, INDEX_NAME, MIN(NON_UNIQUE), GROUP_CONCAT(COLUMN_NAME ORDER BY SEQ_IN_INDEX)
                FROM information_schema.STATISTICS WHERE TABLE_SCHEMA = DATABASE() GROUP BY TABLE_NAME, INDEX_NAME
                """)
        };
    }

    /// <summary>
    /// Changes a section of the file to the form of MySQL 8: integers other than TINYINT(1) have no length, a missing default is always NULL,
    /// and the rule of a foreign key without ON DELETE is called NO ACTION.
    /// </summary>
    public static List<string> ToMySql8(string section, List<string> lines)
    {
        return section switch
        {
            "columns" => [.. lines.Select(line => Regex.Replace(line, @" int\(11\) ", " int ").Replace(" | NULL | ", " | - | "))],
            "foreign keys" => [.. lines.Select(line => Regex.Replace(line, "RESTRICT$", "NO ACTION"))],
            _ => lines
        };
    }
}
