// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq.Expressions;

using YAF.Orm.Expressions;
using YAF.Orm.Queries;
using YAF.Orm.Text;

namespace YAF.Orm;

/// <content>
/// The columns of the query.
/// </content>
public sealed partial class Query<T>
{
    /// <summary>
    /// Selects columns. It replaces the columns that were selected before.
    /// </summary>
    /// <param name="columns">A value of the main table, a whole entity, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> Select(Expression<Func<T, object?>> columns)
    {
        return this.SetSelect(columns, false);
    }

    /// <summary>
    /// Selects columns. It replaces the columns that were selected before.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <param name="columns">A value, a whole entity, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> Select<T1>(Expression<Func<T1, object?>> columns)
    {
        return this.SetSelect(columns, false);
    }

    /// <summary>
    /// Selects columns. It replaces the columns that were selected before.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <typeparam name="T2">The class of the second table.</typeparam>
    /// <param name="columns">A value, a whole entity, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> Select<T1, T2>(Expression<Func<T1, T2, object?>> columns)
    {
        return this.SetSelect(columns, false);
    }

    /// <summary>
    /// Selects columns. It replaces the columns that were selected before.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <typeparam name="T2">The class of the second table.</typeparam>
    /// <typeparam name="T3">The class of the third table.</typeparam>
    /// <param name="columns">A value, a whole entity, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> Select<T1, T2, T3>(Expression<Func<T1, T2, T3, object?>> columns)
    {
        return this.SetSelect(columns, false);
    }

    /// <summary>
    /// Selects columns. It replaces the columns that were selected before.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <typeparam name="T2">The class of the second table.</typeparam>
    /// <typeparam name="T3">The class of the third table.</typeparam>
    /// <typeparam name="T4">The class of the fourth table.</typeparam>
    /// <param name="columns">A value, a whole entity, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> Select<T1, T2, T3, T4>(Expression<Func<T1, T2, T3, T4, object?>> columns)
    {
        return this.SetSelect(columns, false);
    }

    /// <summary>
    /// Selects columns. It replaces the columns that were selected before.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <typeparam name="T2">The class of the second table.</typeparam>
    /// <typeparam name="T3">The class of the third table.</typeparam>
    /// <typeparam name="T4">The class of the fourth table.</typeparam>
    /// <typeparam name="T5">The class of the fifth table.</typeparam>
    /// <param name="columns">A value, a whole entity, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> Select<T1, T2, T3, T4, T5>(Expression<Func<T1, T2, T3, T4, T5, object?>> columns)
    {
        return this.SetSelect(columns, false);
    }

    /// <summary>
    /// Selects columns. It replaces the columns that were selected before.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <typeparam name="T2">The class of the second table.</typeparam>
    /// <typeparam name="T3">The class of the third table.</typeparam>
    /// <typeparam name="T4">The class of the fourth table.</typeparam>
    /// <typeparam name="T5">The class of the fifth table.</typeparam>
    /// <typeparam name="T6">The class of the sixth table.</typeparam>
    /// <param name="columns">A value, a whole entity, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> Select<T1, T2, T3, T4, T5, T6>(Expression<Func<T1, T2, T3, T4, T5, T6, object?>> columns)
    {
        return this.SetSelect(columns, false);
    }

    /// <summary>
    /// Selects columns. It replaces the columns that were selected before.
    /// </summary>
    /// <param name="sql">The columns as SQL.</param>
    /// <returns>This query.</returns>
    public Query<T> Select(string sql)
    {
        this.EnsureNoUnion();
        this.State.Select = new SelectClause([new SelectItem(SqlTextParser.ToPart(sql, this.Dialect.TextSyntax), null)], true, true);
        this.State.IsDistinct = false;

        return this;
    }

    /// <summary>
    /// Leaves out rows that are the same. The selected columns do not change.
    /// </summary>
    /// <returns>This query.</returns>
    public Query<T> SelectDistinct()
    {
        this.EnsureNoUnion();
        this.State.IsDistinct = true;

        return this;
    }

    /// <summary>
    /// Selects columns and leaves out rows that are the same. It replaces the columns that were selected before.
    /// </summary>
    /// <param name="columns">A value of the main table, a whole entity, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> SelectDistinct(Expression<Func<T, object?>> columns)
    {
        return this.SetSelect(columns, true);
    }

    /// <summary>
    /// Selects columns and leaves out rows that are the same. It replaces the columns that were selected before.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <param name="columns">A value, a whole entity, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> SelectDistinct<T1>(Expression<Func<T1, object?>> columns)
    {
        return this.SetSelect(columns, true);
    }

    /// <summary>
    /// Selects columns and leaves out rows that are the same. It replaces the columns that were selected before.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <typeparam name="T2">The class of the second table.</typeparam>
    /// <param name="columns">A value, a whole entity, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> SelectDistinct<T1, T2>(Expression<Func<T1, T2, object?>> columns)
    {
        return this.SetSelect(columns, true);
    }

    /// <summary>
    /// Selects columns and leaves out rows that are the same. It replaces the columns that were selected before.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <typeparam name="T2">The class of the second table.</typeparam>
    /// <typeparam name="T3">The class of the third table.</typeparam>
    /// <param name="columns">A value, a whole entity, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> SelectDistinct<T1, T2, T3>(Expression<Func<T1, T2, T3, object?>> columns)
    {
        return this.SetSelect(columns, true);
    }

    /// <summary>
    /// Selects columns and leaves out rows that are the same. It replaces the columns that were selected before.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <typeparam name="T2">The class of the second table.</typeparam>
    /// <typeparam name="T3">The class of the third table.</typeparam>
    /// <typeparam name="T4">The class of the fourth table.</typeparam>
    /// <param name="columns">A value, a whole entity, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> SelectDistinct<T1, T2, T3, T4>(Expression<Func<T1, T2, T3, T4, object?>> columns)
    {
        return this.SetSelect(columns, true);
    }

    /// <summary>
    /// Selects columns and leaves out rows that are the same. It replaces the columns that were selected before.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <typeparam name="T2">The class of the second table.</typeparam>
    /// <typeparam name="T3">The class of the third table.</typeparam>
    /// <typeparam name="T4">The class of the fourth table.</typeparam>
    /// <typeparam name="T5">The class of the fifth table.</typeparam>
    /// <param name="columns">A value, a whole entity, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> SelectDistinct<T1, T2, T3, T4, T5>(Expression<Func<T1, T2, T3, T4, T5, object?>> columns)
    {
        return this.SetSelect(columns, true);
    }

    /// <summary>
    /// Selects columns and leaves out rows that are the same. It replaces the columns that were selected before.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <typeparam name="T2">The class of the second table.</typeparam>
    /// <typeparam name="T3">The class of the third table.</typeparam>
    /// <typeparam name="T4">The class of the fourth table.</typeparam>
    /// <typeparam name="T5">The class of the fifth table.</typeparam>
    /// <typeparam name="T6">The class of the sixth table.</typeparam>
    /// <param name="columns">A value, a whole entity, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> SelectDistinct<T1, T2, T3, T4, T5, T6>(Expression<Func<T1, T2, T3, T4, T5, T6, object?>> columns)
    {
        return this.SetSelect(columns, true);
    }

    internal Query<T> SetSelect(LambdaExpression columns, bool isDistinct)
    {
        this.EnsureNoUnion();
        var translator = this.Translate(columns);
        var items = translator.ToSelectItems();
        this.State.Select = new SelectClause(items, false, translator.HasAggregate);
        this.State.IsDistinct = isDistinct;

        return this;
    }
}
