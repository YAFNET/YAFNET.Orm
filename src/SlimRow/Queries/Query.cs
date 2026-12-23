// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq.Expressions;

using SlimRow.Models;
using SlimRow.Queries;
using SlimRow.Text;

namespace SlimRow;

/// <summary>
/// A SELECT that is built step by step. A query is not thread-safe.
/// </summary>
public abstract class Query
{
    private protected Query(Dialect dialect, QueryState state)
    {
        this.Dialect = dialect;
        this.State = state;
    }

    /// <summary>
    /// Gets the dialect.
    /// </summary>
    public Dialect Dialect { get; }

    internal QueryState State { get; }

    /// <summary>
    /// Builds the SQL with parameters.
    /// </summary>
    /// <returns>The SQL and its parameters.</returns>
    public SqlStatement ToSql()
    {
        return SqlWriter.ToStatement(this.Dialect, new QueryFragment(this.State, false));
    }

    /// <summary>
    /// Builds the SQL with the values in the text.
    /// </summary>
    /// <returns>The SQL.</returns>
    public string ToInlineSql()
    {
        return SqlWriter.ToInlineText(this.Dialect, new QueryFragment(this.State, false));
    }

    /// <summary>
    /// Builds the SQL that counts the rows of the query. With paging it counts the rows of the page.
    /// </summary>
    /// <returns>The SQL and its parameters.</returns>
    public SqlStatement ToCountSql()
    {
        return SqlWriter.ToStatement(this.Dialect, new QueryFragment(this.State, true));
    }

    /// <summary>
    /// Gets the quoted name of a table for a SQL text, with its schema.
    /// </summary>
    /// <typeparam name="TTable">The class of the table.</typeparam>
    /// <returns>The quoted name.</returns>
    public string Table<TTable>()
    {
        return this.Dialect.QuoteTable(EntityModel.For<TTable>());
    }

    /// <summary>
    /// Gets the quoted name of a column for a SQL text.
    /// </summary>
    /// <typeparam name="TTable">The class of the table.</typeparam>
    /// <param name="property">The property, for example x => x.Name.</param>
    /// <param name="withTable">True to have the name of the table in front.</param>
    /// <returns>The quoted name.</returns>
    public string Column<TTable>(Expression<Func<TTable, object?>> property, bool withTable = false)
    {
        return this.Dialect.QuoteColumn(property, withTable);
    }

    /// <inheritdoc />
    public override string ToString()
    {
        return this.ToSql().Text;
    }
}
