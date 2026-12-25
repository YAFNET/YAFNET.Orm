// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using YAF.Orm.Reading;
using YAF.Orm.Schemas;
using YAF.Orm.Text;

namespace YAF.Orm.Execution;

/// <summary>
/// Reads the catalog of the database. All queries use the connection of the caller and its transaction: another connection would wait for the
/// locks of a changed table.
/// </summary>
internal static class SchemaReader
{
    public static async ValueTask<bool> TableExistsAsync(this CommandExecutor executor, ObjectName table)
    {
        return await executor.HasRowAsync(executor.Dialect.Schema.GetTableQuery(table)).ConfigureAwait(false);
    }

    public static async ValueTask<bool> ViewExistsAsync(this CommandExecutor executor, ObjectName view)
    {
        return await executor.HasRowAsync(executor.Dialect.Schema.GetViewQuery(view)).ConfigureAwait(false);
    }

    public static ValueTask<List<string>> ReadTableNamesAsync(this CommandExecutor executor)
    {
        return executor.ReadTextsAsync(executor.Dialect.Schema.GetTablesQuery(executor.Dialect.Naming.GetSchema(string.Empty)));
    }

    public static ValueTask<List<string>> ReadTextsAsync(this CommandExecutor executor, SqlFragment query)
    {
        return executor.ReadAsync<string>(SqlWriter.ToStatement(executor.Dialect, query), RowShape.FirstColumns);
    }

    /// <summary>
    /// Reads the columns of a table or view. There are none if it does not exist.
    /// </summary>
    public static async ValueTask<List<ColumnInfo>> ReadColumnsAsync(this CommandExecutor executor, ObjectName table)
    {
        var schema = executor.Dialect.Schema;
        var rows = await executor.ReadRowsAsync<ColumnRow>(schema.GetColumnsQuery(table)).ConfigureAwait(false);

        return rows.ConvertAll(schema.ReadColumn);
    }

    public static async ValueTask<List<ConstraintInfo>> ReadConstraintsAsync(this CommandExecutor executor, ObjectName table)
    {
        var rows = await executor.ReadRowsAsync<ConstraintRow>(executor.Dialect.Schema.GetConstraintsQuery(table)).ConfigureAwait(false);

        return
        [
            .. rows.GroupBy(row => row.Id, StringComparer.Ordinal).Select(group => new ConstraintInfo(
                group.First().Name,
                ReadKind(group.First().Kind),
                [.. group.Select(row => row.ColumnName).OfType<string>()]))
        ];
    }

    public static async ValueTask<List<ForeignKeyInfo>> ReadForeignKeysAsync(this CommandExecutor executor, ObjectName table)
    {
        var rows = await executor.ReadRowsAsync<ForeignKeyRow>(executor.Dialect.Schema.GetForeignKeysQuery(table)).ConfigureAwait(false);

        return
        [
            .. rows.GroupBy(row => row.Id, StringComparer.Ordinal).Select(group => new ForeignKeyInfo(
                group.First().Name,
                [.. group.Select(row => row.ColumnName)],
                new ObjectName(group.First().ReferencedSchema, group.First().ReferencedTable),
                [.. group.Select(row => row.ReferencedColumn ?? string.Empty)],
                ForeignKeyRule.Normalize(group.First().OnDelete))
            {
                OnUpdate = ForeignKeyRule.Normalize(group.First().OnUpdate)
            })
        ];
    }

    public static async ValueTask<List<IndexInfo>> ReadIndexesAsync(this CommandExecutor executor, ObjectName table)
    {
        var schema = executor.Dialect.Schema;
        var rows = await executor.ReadRowsAsync<IndexRow>(schema.GetIndexesQuery(table)).ConfigureAwait(false);

        return
        [
            .. rows.GroupBy(row => row.Name, StringComparer.Ordinal).Select(group => new IndexInfo(
                group.Key,
                [.. group.Select(row => row.ColumnName).OfType<string>()],
                group.First().IsUnique)
            {
                IsPrimaryKey = group.First().IsPrimaryKey,
                IsConstraint = group.First().IsConstraint,
                IsPlain = group.All(row => row.IsPlain && row.ColumnName != null),
                HasOwnCollation = group.Any(row => row.HasOwnCollation),
                IncludedColumns = [.. group.Select(row => row.IncludedColumn).OfType<string>()],
                Condition = group.First().Condition is { } condition ? schema.ReadIndexCondition(condition) : null
            })
        ];
    }

    public static async ValueTask<TableInfo> ReadTableAsync(this CommandExecutor executor, ObjectName table)
    {
        return new TableInfo(
            await executor.ReadColumnsAsync(table).ConfigureAwait(false),
            await executor.ReadConstraintsAsync(table).ConfigureAwait(false),
            await executor.ReadForeignKeysAsync(table).ConfigureAwait(false),
            await executor.ReadIndexesAsync(table).ConfigureAwait(false));
    }

    private static ValueTask<List<T>> ReadRowsAsync<T>(this CommandExecutor executor, SqlFragment query)
    {
        return executor.ReadAsync<T>(SqlWriter.ToStatement(executor.Dialect, query), isInternal: true);
    }

    private static async ValueTask<bool> HasRowAsync(this CommandExecutor executor, SqlFragment query)
    {
        return (await executor.ReadFirstAsync<object>(SqlWriter.ToStatement(executor.Dialect, query), RowShape.FirstColumns).ConfigureAwait(false)).IsFound;
    }

    private static ConstraintKind ReadKind(string kind)
    {
        return kind switch
        {
            "p" => ConstraintKind.PrimaryKey,
            "u" => ConstraintKind.Unique,
            "f" => ConstraintKind.ForeignKey,
            "c" => ConstraintKind.Check,
            "d" => ConstraintKind.Default,
            _ => throw new InvalidOperationException($"The kind of constraint '{kind}' is not known.")
        };
    }
}
