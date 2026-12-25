// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq;
using System.Linq.Expressions;

using YAF.Orm.Queries;
using YAF.Orm.Text;

namespace YAF.Orm;

/// <content>
/// The groups, the order and the paging of the query.
/// </content>
public sealed partial class Query<T>
{
    /// <summary>
    /// Groups the rows. It replaces the groups that were set before.
    /// </summary>
    /// <param name="key">A value of the main table, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> GroupBy(Expression<Func<T, object?>> key)
    {
        return this.SetGroups(key);
    }

    /// <summary>
    /// Groups the rows. It replaces the groups that were set before.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <param name="key">A value, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> GroupBy<T1>(Expression<Func<T1, object?>> key)
    {
        return this.SetGroups(key);
    }

    /// <summary>
    /// Groups the rows. It replaces the groups that were set before.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <typeparam name="T2">The class of the second table.</typeparam>
    /// <param name="key">A value, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> GroupBy<T1, T2>(Expression<Func<T1, T2, object?>> key)
    {
        return this.SetGroups(key);
    }

    /// <summary>
    /// Sorts the rows. It replaces the order that was set before.
    /// </summary>
    /// <param name="key">A value of the main table, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> OrderBy(Expression<Func<T, object?>> key)
    {
        return this.AddOrder(key, false, true);
    }

    /// <summary>
    /// Sorts the rows. It replaces the order that was set before.
    /// </summary>
    /// <typeparam name="TTable">The class of the table.</typeparam>
    /// <param name="key">A value, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> OrderBy<TTable>(Expression<Func<TTable, object?>> key)
    {
        return this.AddOrder(key, false, true);
    }

    /// <summary>
    /// Sorts the rows, the largest value first. It replaces the order that was set before.
    /// </summary>
    /// <param name="key">A value of the main table, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> OrderByDescending(Expression<Func<T, object?>> key)
    {
        return this.AddOrder(key, true, true);
    }

    /// <summary>
    /// Sorts the rows, the largest value first. It replaces the order that was set before.
    /// </summary>
    /// <typeparam name="TTable">The class of the table.</typeparam>
    /// <param name="key">A value, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> OrderByDescending<TTable>(Expression<Func<TTable, object?>> key)
    {
        return this.AddOrder(key, true, true);
    }

    /// <summary>
    /// Sorts rows that are the same in the order so far.
    /// </summary>
    /// <param name="key">A value of the main table, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> ThenBy(Expression<Func<T, object?>> key)
    {
        return this.AddOrder(key, false, false);
    }

    /// <summary>
    /// Sorts rows that are the same in the order so far.
    /// </summary>
    /// <typeparam name="TTable">The class of the table.</typeparam>
    /// <param name="key">A value, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> ThenBy<TTable>(Expression<Func<TTable, object?>> key)
    {
        return this.AddOrder(key, false, false);
    }

    /// <summary>
    /// Sorts rows that are the same in the order so far, the largest value first.
    /// </summary>
    /// <param name="key">A value of the main table, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> ThenByDescending(Expression<Func<T, object?>> key)
    {
        return this.AddOrder(key, true, false);
    }

    /// <summary>
    /// Sorts rows that are the same in the order so far, the largest value first.
    /// </summary>
    /// <typeparam name="TTable">The class of the table.</typeparam>
    /// <param name="key">A value, or an object with several of them.</param>
    /// <returns>This query.</returns>
    public Query<T> ThenByDescending<TTable>(Expression<Func<TTable, object?>> key)
    {
        return this.AddOrder(key, true, false);
    }

    /// <summary>
    /// Sorts the rows. It replaces the order that was set before.
    /// </summary>
    /// <param name="sql">The order as SQL, for example the name of a selected value.</param>
    /// <returns>This query.</returns>
    public Query<T> OrderBy(string sql)
    {
        this.State.OrderBy.Clear();
        this.State.OrderBy.Add(new OrderItem(SqlTextParser.ToPart(sql, this.Dialect.TextSyntax), false, true));

        return this;
    }

    /// <summary>
    /// Skips rows. For the paging of a UNION ALL it is used for the whole result.
    /// </summary>
    /// <param name="count">The number of rows, 0 for none.</param>
    /// <returns>This query.</returns>
    public Query<T> Skip(int count)
    {
        this.State.Skip = Guard.NotNegative(count, nameof(count));

        return this;
    }

    /// <summary>
    /// Limits the number of rows.
    /// </summary>
    /// <param name="count">The largest number of rows. With 0 there are no rows.</param>
    /// <returns>This query.</returns>
    public Query<T> Take(int count)
    {
        this.State.Take = Guard.NotNegative(count, nameof(count));

        return this;
    }

    /// <summary>
    /// Limits the number of rows, without skipping any.
    /// </summary>
    /// <param name="count">The largest number of rows.</param>
    /// <returns>This query.</returns>
    public Query<T> Limit(int count)
    {
        return this.Limit(0, count);
    }

    /// <summary>
    /// Skips rows and limits the number of the following ones.
    /// </summary>
    /// <param name="skip">The number of rows to skip.</param>
    /// <param name="count">The largest number of rows.</param>
    /// <returns>This query.</returns>
    public Query<T> Limit(int skip, int count)
    {
        return this.Skip(skip).Take(count);
    }

    private Query<T> SetGroups(LambdaExpression key)
    {
        this.EnsureNoUnion();
        var groups = this.Translate(key).ToKeys();
        this.State.GroupBy.Clear();
        this.State.GroupBy.AddRange(groups.Select(group => group.Sql));

        return this;
    }

    private Query<T> AddOrder(LambdaExpression key, bool isDescending, bool isFirst)
    {
        var items = this.Translate(key).ToKeys().Select(item => new OrderItem(item.Sql, isDescending, IsDate: item.IsDate)).ToList();

        if (isFirst)
        {
            this.State.OrderBy.Clear();
        }

        this.State.OrderBy.AddRange(items);

        return this;
    }
}
