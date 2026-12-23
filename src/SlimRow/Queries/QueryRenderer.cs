// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using SlimRow.Expressions;
using SlimRow.Text;

namespace SlimRow.Queries;

/// <summary>
/// Writes the SQL of a query.
/// </summary>
internal static class QueryRenderer
{
    /// <summary>
    /// Gets the statement of a query. The names of the result are known if it is an entity.
    /// </summary>
    public static SqlStatement ToStatement(Dialect dialect, QueryState query)
    {
        var statement = SqlWriter.ToStatement(dialect, new QueryFragment(query, false));

        return query.Select == null && query.Unions.Count == 0 && query.Main.Alias == null
            ? statement.WithColumnNames(dialect.ColumnLists.Get(dialect, query.Main).Names)
            : statement;
    }

    /// <summary>
    /// Writes the comments in front of a statement.
    /// </summary>
    public static void WriteTags(SqlWriter writer, QueryState query)
    {
        foreach (var line in query.Tags)
        {
            writer.Write("-- ");
            writer.Write(line);
            writer.Write("\n");
        }
    }

    /// <summary>
    /// Writes the DELETE for the rows of a query that has only conditions.
    /// </summary>
    public static void WriteDelete(SqlWriter writer, QueryState query)
    {
        writer.Scope = CreateScope(query, null);
        writer.Write("DELETE ");

        if (query.Main.Alias != null && writer.Dialect.DeletesByAlias)
        {
            writer.Write(writer.Dialect.QuoteName(query.Main.Alias));
            writer.Write(" ");
        }

        writer.Write("FROM ");
        query.Main.WriteTo(writer);
        WriteCondition(writer, " WHERE ", query.Where);
        writer.Scope = null;
    }

    /// <summary>
    /// Writes a query with its order and paging.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="query">The query.</param>
    /// <param name="isTable">True if the result is used like a table: each column needs a name that is there only once.</param>
    public static void Write(SqlWriter writer, QueryState query, bool isTable)
    {
        var scope = writer.Scope;
        var shared = writer.SharedParameters;
        var isUnion = query.Unions.Count > 0;

        if (isUnion && query.HasPaging && (isTable || scope != null))
        {
            WriteInnerUnionPage(writer, query);
            return;
        }

        var paging = query.HasPaging ? writer.Dialect.GetPaging(query.Skip, query.Take, isUnion) : null;
        var inner = CreateScope(query, scope);

        WriteSelect(writer, query, inner, paging?.AfterSelect, isTable);

        foreach (var union in query.Unions)
        {
            WriteUnion(writer, union, isTable);
        }

        writer.Scope = inner;

        if (isUnion)
        {
            WriteUnionOrder(writer, query, paging);
        }
        else
        {
            WriteOrder(writer, query, paging, scope != null || isTable);
        }

        writer.SharedParameters = null;

        if (paging?.AtEnd != null)
        {
            writer.Write(" ");
            paging.AtEnd.WriteTo(writer);
        }

        writer.Scope = scope;
        writer.SharedParameters = shared;
    }

    /// <summary>
    /// Writes a query that is a value or the list of an IN.
    /// </summary>
    public static void WriteSubquery(SqlWriter writer, QueryState query, bool isList)
    {
        if (query.Select is not { IsText: true } && GetItems(query).Count != 1)
        {
            throw new InvalidOperationException($"A query that is used as a value has to select one column, the one of {query.Main.Model.Name} selects {GetItems(query).Count}.");
        }

        if (isList && query.HasPaging && !writer.Dialect.AllowsLimitInList)
        {
            writer.Write("SELECT * FROM (");
            Write(writer, query, true);
            writer.Write(") AS ");
            writer.Write(writer.Dialect.QuoteName("q"));
        }
        else
        {
            Write(writer, query, false);
        }
    }

    /// <summary>
    /// Writes a query that counts the rows of another one. The order has no effect on the number and is left out, unless the paging
    /// needs it.
    /// </summary>
    public static void WriteCount(SqlWriter writer, QueryState query)
    {
        if (!query.HasPaging)
        {
            query = query.Clone();
            query.OrderBy.Clear();
        }

        var isSimple = !query.HasPaging && !query.IsDistinct && query.GroupBy.Count == 0 && query.Having == null
                       && query.Unions.Count == 0 && query.Select is not { HasAggregate: true };

        if (isSimple)
        {
            query.Select = new SelectClause([new SelectItem("COUNT(*)", null)], true, true);
            Write(writer, query, false);
            return;
        }

        writer.Write("SELECT COUNT(*) FROM (");
        Write(writer, query, true);
        writer.Write(") AS ");
        writer.Write(writer.Dialect.QuoteName("q"));
    }

    /// <summary>
    /// Writes a UNION ALL with paging inside of another query. SQL Server ignores OFFSET and FETCH there without an error, so the
    /// paging is done by a SELECT around the union.
    /// </summary>
    private static void WriteInnerUnionPage(SqlWriter writer, QueryState query)
    {
        var scope = writer.Scope;
        var paging = writer.Dialect.GetPaging(query.Skip, query.Take, false);
        var union = query.Clone();
        union.OrderBy.Clear();
        union.Skip = 0;
        union.Take = null;

        writer.Write("SELECT ");
        paging.AfterSelect?.WriteTo(writer);
        writer.Write(paging.AfterSelect == null ? "* FROM (" : " * FROM (");
        Write(writer, union, true);
        writer.Write(") AS ");
        writer.Write(writer.Dialect.QuoteName("u"));

        writer.Scope = CreateScope(query, scope);
        WriteUnionOrder(writer, query, paging);
        writer.Scope = scope;

        if (paging.AtEnd != null)
        {
            writer.Write(" ");
            paging.AtEnd.WriteTo(writer);
        }
    }

    private static SourceScope CreateScope(QueryState query, SourceScope? outer)
    {
        if (query.Joins.Count == 0)
        {
            return new SourceScope([query.Main], false, outer);
        }

        TableSource[] sources = [query.Main, .. query.Joins.Where(join => join.Source != null).Select(join => join.Source!)];

        return new SourceScope(sources, sources.Length <= query.Joins.Count, outer);
    }

    /// <summary>
    /// Writes a SELECT from the columns to HAVING. The scope of the writer is the same as before.
    /// </summary>
    private static void WriteSelect(SqlWriter writer, QueryState query, SourceScope scope, SqlFragment? afterSelect, bool isTable)
    {
        writer.Scope = scope;
        scope.EnsureUniqueNames(writer.Dialect);

        writer.SharedParameters = null;
        writer.Write(query.IsDistinct ? "SELECT DISTINCT " : "SELECT ");

        if (afterSelect != null)
        {
            afterSelect.WriteTo(writer);
            writer.Write(" ");
        }

        // the same expression has to be the same text in SELECT, GROUP BY, HAVING and ORDER BY
        var shared = query.IsDistinct || query.GroupBy.Count > 0 ? new List<SqlParameterValue>() : null;
        writer.SharedParameters = shared;
        WriteColumns(writer, query, isTable);
        writer.SharedParameters = null;

        writer.Write(" FROM ");
        query.Main.WriteTo(writer);

        foreach (var join in query.Joins)
        {
            WriteJoin(writer, join);
        }

        WriteCondition(writer, " WHERE ", query.Where);

        writer.SharedParameters = shared;

        for (var i = 0; i < query.GroupBy.Count; i++)
        {
            writer.Write(i == 0 ? " GROUP BY " : ", ");
            query.GroupBy[i].WriteTo(writer);
        }

        WriteCondition(writer, " HAVING ", query.Having);
        writer.Scope = scope.Outer;
    }

    private static void WriteJoin(SqlWriter writer, JoinClause join)
    {
        writer.Write(" ");

        if (join.Source != null)
        {
            writer.Write(join.Keyword);
            writer.Write(" ");
            join.Source.WriteTo(writer);
            writer.Write(" ON ");
        }

        join.Sql.WriteTo(writer);
    }

    private static void WriteCondition(SqlWriter writer, string keyword, Operand? condition)
    {
        if (condition != null)
        {
            writer.Write(keyword);
            OperandComposer.ToSql(condition).WriteTo(writer);
        }
    }

    private static IReadOnlyList<SelectItem> GetItems(QueryState query)
    {
        return query.Select?.Items
               ?? [.. query.Main.Model.Columns.Select(column => new SelectItem(new ColumnFragment(SourceReference.To(query.Main), column), null))];
    }

    private static void WriteColumns(SqlWriter writer, QueryState query, bool isTable)
    {
        if (query.Select == null && !isTable)
        {
            writer.Write(writer.Dialect.ColumnLists.Get(writer.Dialect, query.Main).Sql);
            return;
        }

        var items = GetItems(query);
        var usedNames = isTable ? new HashSet<string>(StringComparer.OrdinalIgnoreCase) : null;

        for (var i = 0; i < items.Count; i++)
        {
            if (i > 0)
            {
                writer.Write(", ");
            }

            var item = items[i];
            item.Sql.WriteTo(writer);

            if (query.Select is { IsText: true })
            {
                continue;
            }

            var columnName = item.Sql is ColumnFragment column ? writer.Dialect.Naming.GetColumnName(column.Column.Name) : null;
            var name = item.Name ?? columnName;

            if (usedNames != null && (name == null || !usedNames.Add(name)))
            {
                name = "c" + i.ToString(CultureInfo.InvariantCulture);
                usedNames.Add(name);
            }

            if (name != null && name != columnName)
            {
                writer.Write(" AS ");
                writer.Write(writer.Dialect.QuoteName(name));
            }
        }
    }

    private static void WriteUnion(SqlWriter writer, QueryState query, bool isTable)
    {
        writer.Write(" UNION ALL ");

        if (query.HasPaging)
        {
            writer.Write("SELECT * FROM (");
            Write(writer, query, true);
            writer.Write(") AS ");
            writer.Write(writer.Dialect.QuoteName("q"));
            return;
        }

        // an order without paging has no effect on a part of a union
        WriteSelect(writer, query, CreateScope(query, writer.Scope), null, isTable);

        foreach (var union in query.Unions)
        {
            WriteUnion(writer, union, isTable);
        }
    }

    private static void WriteOrder(SqlWriter writer, QueryState query, PagingClauses? paging, bool isInner)
    {
        if (query.OrderBy.Count == 0)
        {
            if (paging is { NeedsOrder: true })
            {
                WriteDefaultOrder(writer, query);
            }

            return;
        }

        if (paging == null && isInner && !writer.Dialect.AllowsOrderInSubquery)
        {
            return;
        }

        for (var i = 0; i < query.OrderBy.Count; i++)
        {
            writer.Write(i == 0 ? " ORDER BY " : ", ");
            query.OrderBy[i].Sql.WriteTo(writer);
            writer.Write(query.OrderBy[i].IsDescending ? " DESC" : string.Empty);
        }
    }

    /// <summary>
    /// The order of a union can only use its columns, so an expression is replaced with the position of the column.
    /// </summary>
    private static void WriteUnionOrder(SqlWriter writer, QueryState query, PagingClauses? paging)
    {
        if (query.OrderBy.Count == 0)
        {
            writer.Write(paging is { NeedsOrder: true } ? " ORDER BY 1" : string.Empty);
            return;
        }

        List<string> columns = query.Select is { IsText: true }
            ? []
            : [.. GetItems(query).Select(item => writer.ToComparableText(item.Sql))];

        for (var i = 0; i < query.OrderBy.Count; i++)
        {
            var order = query.OrderBy[i];
            writer.Write(i == 0 ? " ORDER BY " : ", ");

            if (order.IsText)
            {
                order.Sql.WriteTo(writer);
                continue;
            }

            var text = writer.ToComparableText(order.Sql);
            var position = columns.IndexOf(text) + 1;

            writer.Write(position > 0
                ? position.ToString(CultureInfo.InvariantCulture)
                : throw new InvalidOperationException($"The result of a UNION ALL can only be sorted by a selected column, {text} is not selected."));

            writer.Write(order.IsDescending ? " DESC" : string.Empty);
        }
    }

    /// <summary>
    /// Writes an order that is valid for the query: the primary key, the groups, or the position of a selected column if only
    /// these can be used.
    /// </summary>
    private static void WriteDefaultOrder(SqlWriter writer, QueryState query)
    {
        IReadOnlyList<SqlFragment> keys;

        if (query.IsDistinct || (query.GroupBy.Count == 0 && query.Select is { HasAggregate: true }))
        {
            var count = query.Select is { IsText: true } ? 1 : GetItems(query).Count;
            keys = [.. Enumerable.Range(1, count).Select(position => (SqlFragment)position.ToString(CultureInfo.InvariantCulture))];
        }
        else if (query.GroupBy.Count > 0)
        {
            keys = query.GroupBy;
        }
        else
        {
            keys = [.. query.Main.Model.PrimaryKey.Select(column => new ColumnFragment(SourceReference.To(query.Main), column))];
        }

        writer.Write(" ORDER BY ");
        new CompositeFragment(keys.Count > 0 ? keys : ["(SELECT NULL)"], ", ").WriteTo(writer);
    }
}
