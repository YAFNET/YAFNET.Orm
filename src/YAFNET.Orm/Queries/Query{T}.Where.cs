// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq.Expressions;

using YAF.Orm.Expressions;
using YAF.Orm.Text;

namespace YAF.Orm;

/// <content>
/// The conditions of the query.
/// </content>
public sealed partial class Query<T>
{
    /// <summary>
    /// Adds a condition. Several conditions are combined with AND.
    /// </summary>
    /// <param name="condition">The condition for the main table.</param>
    /// <returns>This query.</returns>
    public Query<T> Where(Expression<Func<T, bool>> condition)
    {
        return this.AddWhere(condition, false);
    }

    /// <summary>
    /// Adds a condition. Several conditions are combined with AND.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <param name="condition">The condition.</param>
    /// <returns>This query.</returns>
    public Query<T> Where<T1>(Expression<Func<T1, bool>> condition)
    {
        return this.AddWhere(condition, false);
    }

    /// <summary>
    /// Adds a condition. Several conditions are combined with AND.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <typeparam name="T2">The class of the second table.</typeparam>
    /// <param name="condition">The condition.</param>
    /// <returns>This query.</returns>
    public Query<T> Where<T1, T2>(Expression<Func<T1, T2, bool>> condition)
    {
        return this.AddWhere(condition, false);
    }

    /// <summary>
    /// Adds a condition. Several conditions are combined with AND.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <typeparam name="T2">The class of the second table.</typeparam>
    /// <typeparam name="T3">The class of the third table.</typeparam>
    /// <param name="condition">The condition.</param>
    /// <returns>This query.</returns>
    public Query<T> Where<T1, T2, T3>(Expression<Func<T1, T2, T3, bool>> condition)
    {
        return this.AddWhere(condition, false);
    }

    /// <summary>
    /// Adds a condition. Several conditions are combined with AND.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <typeparam name="T2">The class of the second table.</typeparam>
    /// <typeparam name="T3">The class of the third table.</typeparam>
    /// <typeparam name="T4">The class of the fourth table.</typeparam>
    /// <param name="condition">The condition.</param>
    /// <returns>This query.</returns>
    public Query<T> Where<T1, T2, T3, T4>(Expression<Func<T1, T2, T3, T4, bool>> condition)
    {
        return this.AddWhere(condition, false);
    }

    /// <summary>
    /// Adds a condition. Several conditions are combined with AND.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <typeparam name="T2">The class of the second table.</typeparam>
    /// <typeparam name="T3">The class of the third table.</typeparam>
    /// <typeparam name="T4">The class of the fourth table.</typeparam>
    /// <typeparam name="T5">The class of the fifth table.</typeparam>
    /// <param name="condition">The condition.</param>
    /// <returns>This query.</returns>
    public Query<T> Where<T1, T2, T3, T4, T5>(Expression<Func<T1, T2, T3, T4, T5, bool>> condition)
    {
        return this.AddWhere(condition, false);
    }

    /// <summary>
    /// Adds a condition. Several conditions are combined with AND.
    /// </summary>
    /// <param name="sql">The condition as SQL. A value is written as @name.</param>
    /// <param name="parameters">The values: an object with a property for each name, or a dictionary.</param>
    /// <returns>This query.</returns>
    public Query<T> Where(string sql, object? parameters = null)
    {
        return this.AddWhere(Operand.OfText(SqlTextParser.ParsePart(sql, parameters, this.Dialect.TextSyntax), typeof(bool)), false);
    }

    /// <summary>
    /// Adds a condition with AND.
    /// </summary>
    /// <param name="condition">The condition for the main table.</param>
    /// <returns>This query.</returns>
    public Query<T> And(Expression<Func<T, bool>> condition)
    {
        return this.AddWhere(condition, false);
    }

    /// <summary>
    /// Adds a condition with AND.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <param name="condition">The condition.</param>
    /// <returns>This query.</returns>
    public Query<T> And<T1>(Expression<Func<T1, bool>> condition)
    {
        return this.AddWhere(condition, false);
    }

    /// <summary>
    /// Adds a condition with AND.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <typeparam name="T2">The class of the second table.</typeparam>
    /// <param name="condition">The condition.</param>
    /// <returns>This query.</returns>
    public Query<T> And<T1, T2>(Expression<Func<T1, T2, bool>> condition)
    {
        return this.AddWhere(condition, false);
    }

    /// <summary>
    /// Adds a condition with AND.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <typeparam name="T2">The class of the second table.</typeparam>
    /// <typeparam name="T3">The class of the third table.</typeparam>
    /// <param name="condition">The condition.</param>
    /// <returns>This query.</returns>
    public Query<T> And<T1, T2, T3>(Expression<Func<T1, T2, T3, bool>> condition)
    {
        return this.AddWhere(condition, false);
    }

    /// <summary>
    /// Adds a condition with AND.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <typeparam name="T2">The class of the second table.</typeparam>
    /// <typeparam name="T3">The class of the third table.</typeparam>
    /// <typeparam name="T4">The class of the fourth table.</typeparam>
    /// <param name="condition">The condition.</param>
    /// <returns>This query.</returns>
    public Query<T> And<T1, T2, T3, T4>(Expression<Func<T1, T2, T3, T4, bool>> condition)
    {
        return this.AddWhere(condition, false);
    }

    /// <summary>
    /// Adds a condition with AND.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <typeparam name="T2">The class of the second table.</typeparam>
    /// <typeparam name="T3">The class of the third table.</typeparam>
    /// <typeparam name="T4">The class of the fourth table.</typeparam>
    /// <typeparam name="T5">The class of the fifth table.</typeparam>
    /// <param name="condition">The condition.</param>
    /// <returns>This query.</returns>
    public Query<T> And<T1, T2, T3, T4, T5>(Expression<Func<T1, T2, T3, T4, T5, bool>> condition)
    {
        return this.AddWhere(condition, false);
    }

    /// <summary>
    /// Adds a condition with AND.
    /// </summary>
    /// <param name="sql">The condition as SQL. A value is written as @name.</param>
    /// <param name="parameters">The values: an object with a property for each name, or a dictionary.</param>
    /// <returns>This query.</returns>
    public Query<T> And(string sql, object? parameters = null)
    {
        return this.AddWhere(Operand.OfText(SqlTextParser.ParsePart(sql, parameters, this.Dialect.TextSyntax), typeof(bool)), false);
    }

    /// <summary>
    /// Adds a condition with OR. All conditions before it are one side of the OR.
    /// </summary>
    /// <param name="condition">The condition for the main table.</param>
    /// <returns>This query.</returns>
    public Query<T> Or(Expression<Func<T, bool>> condition)
    {
        return this.AddWhere(condition, true);
    }

    /// <summary>
    /// Adds a condition with OR. All conditions before it are one side of the OR.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <param name="condition">The condition.</param>
    /// <returns>This query.</returns>
    public Query<T> Or<T1>(Expression<Func<T1, bool>> condition)
    {
        return this.AddWhere(condition, true);
    }

    /// <summary>
    /// Adds a condition with OR. All conditions before it are one side of the OR.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <typeparam name="T2">The class of the second table.</typeparam>
    /// <param name="condition">The condition.</param>
    /// <returns>This query.</returns>
    public Query<T> Or<T1, T2>(Expression<Func<T1, T2, bool>> condition)
    {
        return this.AddWhere(condition, true);
    }

    /// <summary>
    /// Adds a condition with OR. All conditions before it are one side of the OR.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <typeparam name="T2">The class of the second table.</typeparam>
    /// <typeparam name="T3">The class of the third table.</typeparam>
    /// <param name="condition">The condition.</param>
    /// <returns>This query.</returns>
    public Query<T> Or<T1, T2, T3>(Expression<Func<T1, T2, T3, bool>> condition)
    {
        return this.AddWhere(condition, true);
    }

    /// <summary>
    /// Adds a condition with OR. All conditions before it are one side of the OR.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <typeparam name="T2">The class of the second table.</typeparam>
    /// <typeparam name="T3">The class of the third table.</typeparam>
    /// <typeparam name="T4">The class of the fourth table.</typeparam>
    /// <param name="condition">The condition.</param>
    /// <returns>This query.</returns>
    public Query<T> Or<T1, T2, T3, T4>(Expression<Func<T1, T2, T3, T4, bool>> condition)
    {
        return this.AddWhere(condition, true);
    }

    /// <summary>
    /// Adds a condition with OR. All conditions before it are one side of the OR.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <typeparam name="T2">The class of the second table.</typeparam>
    /// <typeparam name="T3">The class of the third table.</typeparam>
    /// <typeparam name="T4">The class of the fourth table.</typeparam>
    /// <typeparam name="T5">The class of the fifth table.</typeparam>
    /// <param name="condition">The condition.</param>
    /// <returns>This query.</returns>
    public Query<T> Or<T1, T2, T3, T4, T5>(Expression<Func<T1, T2, T3, T4, T5, bool>> condition)
    {
        return this.AddWhere(condition, true);
    }

    /// <summary>
    /// Adds a condition with OR. All conditions before it are one side of the OR.
    /// </summary>
    /// <param name="sql">The condition as SQL. A value is written as @name.</param>
    /// <param name="parameters">The values: an object with a property for each name, or a dictionary.</param>
    /// <returns>This query.</returns>
    public Query<T> Or(string sql, object? parameters = null)
    {
        return this.AddWhere(Operand.OfText(SqlTextParser.ParsePart(sql, parameters, this.Dialect.TextSyntax), typeof(bool)), true);
    }

    /// <summary>
    /// Adds a condition for the groups. Several conditions are combined with AND.
    /// </summary>
    /// <param name="condition">The condition for the main table.</param>
    /// <returns>This query.</returns>
    public Query<T> Having(Expression<Func<T, bool>> condition)
    {
        return this.AddHaving(condition);
    }

    /// <summary>
    /// Adds a condition for the groups. Several conditions are combined with AND.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <param name="condition">The condition.</param>
    /// <returns>This query.</returns>
    public Query<T> Having<T1>(Expression<Func<T1, bool>> condition)
    {
        return this.AddHaving(condition);
    }

    /// <summary>
    /// Adds a condition for the groups. Several conditions are combined with AND.
    /// </summary>
    /// <typeparam name="T1">The class of the first table.</typeparam>
    /// <typeparam name="T2">The class of the second table.</typeparam>
    /// <param name="condition">The condition.</param>
    /// <returns>This query.</returns>
    public Query<T> Having<T1, T2>(Expression<Func<T1, T2, bool>> condition)
    {
        return this.AddHaving(condition);
    }

    private Query<T> AddWhere(LambdaExpression condition, bool isOr)
    {
        return this.AddWhere(this.Translate(condition).ToCondition(), isOr);
    }

    internal Query<T> AddWhere(Operand condition, bool isOr)
    {
        this.EnsureNoUnion();

        if (this.State.Where == null)
        {
            this.State.Where = condition;
        }
        else
        {
            this.State.Where = isOr
                ? OperandComposer.Or(this.State.Where, condition)
                : OperandComposer.And(this.State.Where, condition);
        }

        return this;
    }

    private Query<T> AddHaving(LambdaExpression condition)
    {
        this.EnsureNoUnion();
        var having = this.Translate(condition).ToCondition();
        this.State.Having = this.State.Having == null ? having : OperandComposer.And(this.State.Having, having);

        return this;
    }
}
