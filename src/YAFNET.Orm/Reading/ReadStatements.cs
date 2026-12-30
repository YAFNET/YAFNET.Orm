// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

using YAF.Orm.Expressions;
using YAF.Orm.Models;
using YAF.Orm.Queries;
using YAF.Orm.Text;

namespace YAF.Orm.Reading;

/// <summary>
/// Builds the statements of the reading methods. A query of the caller is never changed.
/// </summary>
internal static class ReadStatements
{
    /// <summary>
    /// Selects the rows of a condition, or all rows.
    /// </summary>
    public static Query<T> Where<T>(Dialect dialect, Expression<Func<T, bool>>? where)
    {
        var query = dialect.From<T>();

        return where == null ? query : query.Where(where);
    }

    /// <summary>
    /// Selects the rows in which each column has the value of the property with the same name.
    /// </summary>
    public static Query<T> WhereEqual<T>(Dialect dialect, object values)
    {
        var query = dialect.From<T>();
        var model = EntityModel.For<T>();
        var arguments = SqlArguments.Read(Guard.NotNull(values, nameof(values)));

        if (arguments.Count == 0)
        {
            throw new ArgumentException("There is no property to compare.", nameof(values));
        }

        foreach (var argument in arguments)
        {
            var column = model.Columns.FirstOrDefault(other => string.Equals(other.Property.Name, argument.Key, StringComparison.OrdinalIgnoreCase))
                         ?? throw new ArgumentException($"{model.Name} has no column for the property {argument.Key}.", nameof(values));

            var value = column.ToStoredValue(argument.Value.Value is DBNull ? null : argument.Value.Value);
            var sql = value == null
                ? SqlFragment.Of(dialect.QuoteColumn(column), " IS NULL")
                : KeyCondition.Match(dialect, column, value);

            query.AddWhere(Operand.OfText(sql, typeof(bool)), false);
        }

        return query;
    }

    public static Query<T> ById<T>(Dialect dialect, object id)
    {
        var key = KeyCondition.GetSingleKey(EntityModel.For<T>());
        var condition = KeyCondition.Match(dialect, key, key.ToStoredValue(Guard.NotNull(id, nameof(id))));

        return dialect.From<T>().AddWhere(Operand.OfText(condition, typeof(bool)), false);
    }

    /// <summary>
    /// Selects the rows in which a column has one of the values.
    /// </summary>
    public static Query<T> ByValues<T>(Dialect dialect, ColumnModel column, IEnumerable values)
    {
        return dialect.From<T>().AddWhere(Operand.OfText(KeyCondition.MatchAny(dialect, column, values), typeof(bool)), false);
    }

    /// <summary>
    /// Parses a SQL text with its parameters.
    /// </summary>
    public static SqlStatement ForText(Dialect dialect, string sql, object? parameters)
    {
        return SqlWriter.ToStatement(dialect, SqlTextParser.Parse(sql, parameters, dialect.TextSyntax));
    }

    /// <summary>
    /// Gets the statement for rows of a class. A query without selected columns selects those of its main table, or those of a joined
    /// table if the result is its class.
    /// </summary>
    public static SqlStatement ForRows(Dialect dialect, Query query, Type resultType, bool onlyFirst = false)
    {
        var state = GetState(dialect, query);

        if (state.Select == null
            && state.Unions.Count == 0
            && state.Main.Model.Type != resultType
            && state.Joins.Any(join => join.Source?.Model.Type == resultType))
        {
            state.Select = SelectEntities([EntityModel.For(resultType)]);
        }

        if (onlyFirst)
        {
            TakeOne(state);
        }

        return Build(dialect, state);
    }

    /// <summary>
    /// Gets the statement for several entities in each row. A query without selected columns selects all of them.
    /// </summary>
    public static SqlStatement ForEntities(Dialect dialect, Query query, params Type[] types)
    {
        var state = GetState(dialect, query);
        SelectEntities(state, [.. types.Select(EntityModel.For)]);

        return Build(dialect, state);
    }

    /// <summary>
    /// Gets a statement that has a row if the query has one.
    /// </summary>
    public static SqlStatement ForExists(Dialect dialect, Query query)
    {
        var state = GetState(dialect, query);

        if (!state.IsDistinct && state.GroupBy.Count == 0 && state.Having == null && state.Unions.Count == 0 && state.Select is not { HasAggregate: true })
        {
            state.Select = new SelectClause([new SelectItem("1", null)], true, false);
        }

        if (state.Skip == 0)
        {
            state.OrderBy.Clear();
        }

        TakeOne(state);

        return Build(dialect, state);
    }

    public static SqlStatement ForCount(Dialect dialect, Query query)
    {
        EnsureSameDatabase(dialect, query);

        return query.ToCountSql();
    }

    public static void EnsureSameDatabase(Dialect dialect, Query query)
    {
        if (Guard.NotNull(query, nameof(query)).Dialect.Kind != dialect.Kind)
        {
            throw new ArgumentException($"A query for {query.Dialect.ServerName} can't be used with a connection for {dialect.ServerName}.", nameof(query));
        }
    }

    private static QueryState GetState(Dialect dialect, Query query)
    {
        EnsureSameDatabase(dialect, query);

        return query.State.Clone();
    }

    private static SqlStatement Build(Dialect dialect, QueryState state)
    {
        return QueryRenderer.ToStatement(dialect, state);
    }

    private static void TakeOne(QueryState state)
    {
        state.Take = Math.Min(1, state.Take ?? 1);
    }

    /// <summary>
    /// Selects the entities, or checks that the projection has all their columns in the right order. They are read by position, so a wrong
    /// order would give wrong values without an error.
    /// </summary>
    private static void SelectEntities(QueryState state, EntityModel[] models)
    {
        state.Select ??= SelectEntities(models);

        if (!state.Select.IsText)
        {
            EnsureEntities(state.Select, models);
        }

        for (var i = 0; i < state.Unions.Count; i++)
        {
            var union = state.Unions[i].Query.Clone();
            SelectEntities(union, models);
            state.Unions[i] = state.Unions[i] with { Query = union };
        }
    }

    /// <summary>
    /// A class that is there twice is the first and the second table of this class.
    /// </summary>
    private static SelectClause SelectEntities(EntityModel[] models)
    {
        var items = new List<SelectItem>();

        for (var i = 0; i < models.Length; i++)
        {
            var model = models[i];
            var source = SourceReference.To(model.Type, models.Take(i).Count(other => other == model), false);
            items.AddRange(model.Columns.Select(column => new SelectItem(new ColumnFragment(source, column), null)));
        }

        return new SelectClause(items, false, false);
    }

    private static void EnsureEntities(SelectClause select, EntityModel[] models)
    {
        var expected = models.SelectMany(model => model.Columns.Select(column => (Model: model, Column: column))).ToList();

        for (var i = 0; i < Math.Max(expected.Count, select.Items.Count); i++)
        {
            if (i >= expected.Count || i >= select.Items.Count || select.Items[i].Sql is not ColumnFragment fragment || fragment.Column != expected[i].Column)
            {
                var place = i < expected.Count ? $"{expected[i].Model.Name}.{expected[i].Column} is expected" : "there is nothing expected";

                throw new InvalidOperationException(
                    $"The query has to select the whole entities {string.Join(", ", models.Select(model => model.Name))} in this order. At the position {i + 1} {place}.");
            }
        }
    }
}
