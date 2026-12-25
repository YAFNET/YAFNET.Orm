// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using YAF.Orm.Schemas;

namespace YAF.Orm.Sqlite;

/// <summary>
/// Creates a table again from its model and copies the rows, in the order the documentation of SQLite describes for ALTER TABLE. Everything
/// happens in one transaction.
/// </summary>
internal sealed class SqliteTableRebuild(Dialect dialect, SqliteSchema schema, SchemaSession session, TableDefinition table)
{
    private readonly SqlFragment name = SqlFragment.Parameter(table.Name.Name);

    public async ValueTask RunAsync(bool dropColumns)
    {
        var columns = await session.ReadAsync<string>(SqlFragment.Of("SELECT name FROM pragma_table_info(", this.name, ") ORDER BY cid")).ConfigureAwait(false);
        this.CheckColumns(columns, dropColumns);

        var hasForeignKeys = await this.ReadNumberAsync("SELECT foreign_keys FROM pragma_foreign_keys").ConfigureAwait(false) != 0;
        var isLegacy = await this.ReadNumberAsync("SELECT legacy_alter_table FROM pragma_legacy_alter_table").ConfigureAwait(false) != 0;

        if (hasForeignKeys && session.HasTransaction)
        {
            await this.CheckReferencesAsync().ConfigureAwait(false);
        }

        // DROP TABLE would delete the rows of other tables with ON DELETE CASCADE; the setting can't change in a transaction
        var turnOff = hasForeignKeys && !session.HasTransaction;

        try
        {
            if (turnOff)
            {
                await session.ExecuteAsync("PRAGMA foreign_keys = OFF").ConfigureAwait(false);
            }

            // otherwise the new name fails if a view uses the table, which is missing at that moment
            await session.ExecuteAsync("PRAGMA legacy_alter_table = ON").ConfigureAwait(false);
            await session.RunInTransactionAsync(() => this.CopyAsync(columns, hasForeignKeys)).ConfigureAwait(false);
        }
        finally
        {
            await session.RestoreAsync($"PRAGMA legacy_alter_table = {(isLegacy ? "ON" : "OFF")}").ConfigureAwait(false);

            if (turnOff)
            {
                await session.RestoreAsync("PRAGMA foreign_keys = ON").ConfigureAwait(false);
            }
        }
    }

    private void CheckColumns(List<string> columns, bool dropColumns)
    {
        if (columns.Count == 0)
        {
            throw new InvalidOperationException($"The table {table.Name} is not in the database.");
        }

        var unknown = columns.Where(column => !table.Columns.Any(other => IsSame(other.Name, column))).ToList();

        if (unknown.Count > 0 && !dropColumns)
        {
            throw new InvalidOperationException(
                $"The table {table.Name} has columns that are not in {table.ModelName}: {string.Join(", ", unknown)}. Their values would be lost, dropColumns allows it.");
        }
    }

    private async ValueTask CheckReferencesAsync()
    {
        var references = await session.ReadAsync<string>(SqlFragment.Of(
            "SELECT DISTINCT m.name FROM sqlite_master m JOIN pragma_foreign_key_list(m.name) f WHERE m.type = 'table' AND f.\"table\" = ",
            this.name,
            " COLLATE NOCASE")).ConfigureAwait(false);

        // a new one of the table to itself: until the new table has its name it refers to the old one, so DROP TABLE would change the copied rows
        if (references.Count == 0 && table.ForeignKeys.Any(key => key.OnDelete != null && IsSame(key.ReferencedTable.Name, table.Name.Name)))
        {
            references.Add(table.Name.Name);
        }

        if (references.Count > 0)
        {
            throw new InvalidOperationException(
                $"The table {table.Name} can't be built again in an open transaction, there are foreign keys to it from {string.Join(", ", references)}. "
                + "SQLite would delete or change their rows, and it can turn off the foreign keys only outside of a transaction.");
        }
    }

    private async ValueTask CopyAsync(List<string> columns, bool checkForeignKeys)
    {
        var temporary = new ObjectName(null, "yaform_new_" + table.Name.Name);
        var violations = checkForeignKeys ? await this.CountViolationsAsync().ConfigureAwait(false) : 0;
        var objects = await session.ReadAsync<SchemaObject>(SqlFragment.Of(
            "SELECT type AS Type, name AS Name, sql AS Sql FROM sqlite_master WHERE type IN ('index', 'trigger') AND sql IS NOT NULL AND tbl_name = ",
            this.name,
            " COLLATE NOCASE")).ConfigureAwait(false);
        var lost = await this.ReadIndexesWithoutColumnsAsync(columns).ConfigureAwait(false);
        var lastKey = await this.ReadLastKeyAsync().ConfigureAwait(false);

        await session.ExecuteAsync(schema.CreateTable(table, temporary)).ConfigureAwait(false);
        await session.ExecuteAsync(this.CopyRows(columns, temporary)).ConfigureAwait(false);
        await session.ExecuteAsync(schema.DropTable(table.Name)).ConfigureAwait(false);
        await session.ExecuteAsync($"ALTER TABLE {schema.Quote(temporary)} RENAME TO {schema.Quote(table.Name)}").ConfigureAwait(false);

        foreach (var index in table.Indexes)
        {
            await session.ExecuteAsync(schema.CreateIndex(table.Name, index)).ConfigureAwait(false);
        }

        // the text comes from the database itself
        foreach (var other in objects.Where(other => !table.Indexes.Any(index => IsSame(index.Name, other.Name)) && !lost.Contains(other.Name)))
        {
            await session.ExecuteAsync(other.Sql).ConfigureAwait(false);
        }

        await this.RestoreLastKeyAsync(lastKey).ConfigureAwait(false);

        if (checkForeignKeys && await this.CountViolationsAsync().ConfigureAwait(false) > violations)
        {
            throw new InvalidOperationException($"The table {table.Name} can't be built again, its new foreign keys do not allow all rows.");
        }
    }

    private string CopyRows(List<string> columns, ObjectName temporary)
    {
        var targets = new List<string>();
        var values = new List<string>();

        foreach (var column in table.Columns)
        {
            var isKnown = columns.Exists(other => IsSame(other, column.Name));

            if (isKnown || (column.HasEmptyDefault && !column.IsNullable))
            {
                targets.Add(column.Name);
                values.Add(isKnown ? dialect.QuoteName(column.Name) : "''");
            }
        }

        return $"INSERT INTO {schema.Quote(temporary)} ({schema.QuoteColumns(targets)}) SELECT {string.Join(", ", values)} FROM {schema.Quote(table.Name)}";
    }

    /// <summary>
    /// Gets the indexes with a column the new table does not have.
    /// </summary>
    private async ValueTask<List<string>> ReadIndexesWithoutColumnsAsync(List<string> columns)
    {
        var indexes = await session.ReadAsync<IndexRow>(schema.GetIndexesQuery(table.Name)).ConfigureAwait(false);

        return
        [
            .. indexes
                .Where(row => row.ColumnName != null && columns.Contains(row.ColumnName) && !table.Columns.Any(column => IsSame(column.Name, row.ColumnName)))
                .Select(row => row.Name)
        ];
    }

    /// <summary>
    /// Gets the last generated key. The key of a deleted row must not be used again.
    /// </summary>
    private async ValueTask<long> ReadLastKeyAsync()
    {
        return await this.HasSequenceAsync().ConfigureAwait(false)
            ? await this.ReadNumberAsync(SqlFragment.Of("SELECT seq FROM sqlite_sequence WHERE name = ", this.name, " COLLATE NOCASE")).ConfigureAwait(false)
            : 0;
    }

    private async ValueTask RestoreLastKeyAsync(long lastKey)
    {
        if (lastKey == 0 || !table.Columns.Any(column => column.IsAutoIncrement))
        {
            return;
        }

        var key = SqlFragment.Parameter(lastKey);
        await session.ExecuteAsync(SqlFragment.Of("DELETE FROM sqlite_sequence WHERE name = ", this.name)).ConfigureAwait(false);
        await session.ExecuteAsync(SqlFragment.Of("INSERT INTO sqlite_sequence (name, seq) VALUES (", this.name, ", ", key, ")")).ConfigureAwait(false);
    }

    private async ValueTask<bool> HasSequenceAsync()
    {
        return await this.ReadNumberAsync("SELECT COUNT(*) FROM sqlite_master WHERE name = 'sqlite_sequence'").ConfigureAwait(false) > 0;
    }

    private ValueTask<long> CountViolationsAsync()
    {
        return this.ReadNumberAsync("SELECT COUNT(*) FROM pragma_foreign_key_check");
    }

    private async ValueTask<long> ReadNumberAsync(SqlFragment sql)
    {
        return (await session.ReadAsync<long>(sql).ConfigureAwait(false)).FirstOrDefault();
    }

    private static bool IsSame(string first, string second)
    {
        return string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// An index or a trigger.
    /// </summary>
    private sealed class SchemaObject
    {
        public string Type { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public string Sql { get; set; } = string.Empty;
    }
}
