// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq.Expressions;

using YAF.Orm.Expressions;
using YAF.Orm.Models;
using YAF.Orm.Queries;
using YAF.Orm.Text;

namespace YAF.Orm;

/// <summary>
/// A SELECT that is built step by step. Each method except <see cref="Clone"/> changes the query and returns it. Values of captured
/// variables are read when a method is called.
/// </summary>
/// <remarks>
/// A lambda parameter is the first table of its class in the query; if a lambda has two parameters of the same class, the second one is
/// the second table of this class, and so on. In a join the last parameter is always the joined table. Sql.Alias selects a table by
/// its alias.
/// <para>
/// A lambda follows the rules of C#: x.ID == id.Value throws the <see cref="InvalidOperationException"/> of .NET if id is null. This happens
/// when the query is built, no command runs. With x.ID == id the condition is IS NULL then.
/// </para>
/// </remarks>
/// <typeparam name="T">The class of the main table.</typeparam>
public sealed partial class Query<T> : Query
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Query{T}"/> class.
    /// </summary>
    /// <param name="dialect">The dialect.</param>
    /// <param name="alias">The alias of the main table, or null.</param>
    public Query(Dialect dialect, string? alias = null)
        : base(Guard.NotNull(dialect, nameof(dialect)), new QueryState(new TableSource(EntityModel.For<T>(), alias)))
    {
    }

    private Query(Query<T> original)
        : base(original.Dialect, original.State.Clone())
    {
    }

    /// <summary>
    /// Copies the query. Changes of the copy do not change this query.
    /// </summary>
    /// <returns>The copy.</returns>
    public Query<T> Clone()
    {
        return new Query<T>(this);
    }

    /// <summary>
    /// Joins a table. Rows without a match are left out.
    /// </summary>
    /// <typeparam name="TJoin">The class of the joined table.</typeparam>
    /// <param name="condition">The condition with the main table and the joined table.</param>
    /// <param name="alias">The alias of the joined table, or null. It is needed for a table that is in the query twice.</param>
    /// <returns>This query.</returns>
    public Query<T> Join<TJoin>(Expression<Func<T, TJoin, bool>> condition, string? alias = null)
    {
        return this.AddJoin<TJoin>("INNER JOIN", condition, this.State.Main, alias);
    }

    /// <summary>
    /// Joins a table. Rows without a match are left out.
    /// </summary>
    /// <typeparam name="TLeft">The class of a table that is in the query already.</typeparam>
    /// <typeparam name="TJoin">The class of the joined table.</typeparam>
    /// <param name="condition">The condition with both tables.</param>
    /// <param name="alias">The alias of the joined table, or null. It is needed for a table that is in the query twice.</param>
    /// <returns>This query.</returns>
    public Query<T> Join<TLeft, TJoin>(Expression<Func<TLeft, TJoin, bool>> condition, string? alias = null)
    {
        return this.AddJoin<TJoin>("INNER JOIN", condition, null, alias);
    }

    /// <summary>
    /// Joins a table. Rows without a match have NULL in its columns.
    /// </summary>
    /// <typeparam name="TJoin">The class of the joined table.</typeparam>
    /// <param name="condition">The condition with the main table and the joined table.</param>
    /// <param name="alias">The alias of the joined table, or null. It is needed for a table that is in the query twice.</param>
    /// <returns>This query.</returns>
    public Query<T> LeftJoin<TJoin>(Expression<Func<T, TJoin, bool>> condition, string? alias = null)
    {
        return this.AddJoin<TJoin>("LEFT JOIN", condition, this.State.Main, alias);
    }

    /// <summary>
    /// Joins a table. Rows without a match have NULL in its columns.
    /// </summary>
    /// <typeparam name="TLeft">The class of a table that is in the query already.</typeparam>
    /// <typeparam name="TJoin">The class of the joined table.</typeparam>
    /// <param name="condition">The condition with both tables.</param>
    /// <param name="alias">The alias of the joined table, or null. It is needed for a table that is in the query twice.</param>
    /// <returns>This query.</returns>
    public Query<T> LeftJoin<TLeft, TJoin>(Expression<Func<TLeft, TJoin, bool>> condition, string? alias = null)
    {
        return this.AddJoin<TJoin>("LEFT JOIN", condition, null, alias);
    }

    /// <summary>
    /// Adds a join as text. Its columns can be used with Sql.Alias.
    /// </summary>
    /// <param name="sql">The whole join, for example INNER JOIN x ON y. A value is written as @name.</param>
    /// <param name="parameters">The values: an object with a property for each name, or a dictionary.</param>
    /// <returns>This query.</returns>
    public Query<T> RawJoin(string sql, object? parameters = null)
    {
        this.EnsureNoUnion();
        this.State.Joins.Add(new JoinClause(string.Empty, null, SqlTextParser.ParsePart(sql, parameters, this.Dialect.TextSyntax)));

        return this;
    }

    /// <summary>
    /// Adds the rows of another query. The order and the paging of this query are used for the whole result, those of the other query
    /// only for its own rows. The other query is copied.
    /// </summary>
    /// <param name="other">The other query, it has to select the same columns.</param>
    /// <returns>This query.</returns>
    public Query<T> UnionAll(Query other)
    {
        Guard.NotNull(other, nameof(other));

        if (other.Dialect.Kind != this.Dialect.Kind)
        {
            throw new ArgumentException($"A query for {other.Dialect.ServerName} can't be used in one for {this.Dialect.ServerName}.", nameof(other));
        }

        this.State.Unions.Add(other.State.Clone());

        return this;
    }

    /// <summary>
    /// Adds a comment in front of the SQL.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>This query.</returns>
    public Query<T> Tag(string text)
    {
        // each character that ends a line would end the comment
        this.State.Tags.AddRange(Guard.NotNull(text, nameof(text)).Split('\r', '\n', (char)0x85, (char)0x2028, (char)0x2029));

        return this;
    }

    private Query<T> AddJoin<TJoin>(string keyword, LambdaExpression condition, TableSource? left, string? alias)
    {
        this.EnsureNoUnion();
        Guard.NotNull(condition, nameof(condition));
        var source = new TableSource(EntityModel.For<TJoin>(), alias);
        var on = new ExpressionTranslator(this.Dialect, condition, left, source).ToCondition();
        this.State.Joins.Add(new JoinClause(keyword, source, OperandComposer.ToSql(on)));

        return this;
    }

    private ExpressionTranslator Translate(LambdaExpression lambda)
    {
        return new ExpressionTranslator(this.Dialect, Guard.NotNull(lambda, nameof(lambda)));
    }

    /// <summary>
    /// After UNION ALL it would not be clear which part is meant.
    /// </summary>
    private void EnsureNoUnion()
    {
        if (this.State.Unions.Count > 0)
        {
            throw new InvalidOperationException("Only the order, the paging and further queries can be added after UnionAll.");
        }
    }
}
