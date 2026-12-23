// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace SlimRow.Schemas;

/// <content>
/// The queries that read the catalog. They run on the connection of the application, so they see the changes of its transaction.
/// </content>
public abstract partial class SchemaDialect
{
    /// <summary>
    /// Gets a query for the names of all tables.
    /// </summary>
    /// <param name="schema">The schema, or null for the default one.</param>
    /// <returns>The query. It has one column.</returns>
    public abstract SqlFragment GetTablesQuery(string? schema);

    /// <summary>
    /// Gets a query that has a row if a table exists.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <returns>The query.</returns>
    public abstract SqlFragment GetTableQuery(ObjectName table);

    /// <summary>
    /// Gets a query that has a row if a view exists.
    /// </summary>
    /// <param name="view">The view.</param>
    /// <returns>The query.</returns>
    public abstract SqlFragment GetViewQuery(ObjectName view);

    /// <summary>
    /// Gets a query for the functions with a name.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <returns>The query, its column has the quoted name as DROP FUNCTION needs it; or null if the database has no functions.</returns>
    public abstract SqlFragment? GetFunctionsQuery(ObjectName function);

    /// <summary>
    /// Gets a query for the columns of a table or view in their order.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <returns>The query. Its columns are the properties of <see cref="ColumnRow"/>.</returns>
    public abstract SqlFragment GetColumnsQuery(ObjectName table);

    /// <summary>
    /// Gets a query for the constraints of a table.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <returns>The query. Its columns are the properties of <see cref="ConstraintRow"/>, the columns of a constraint are in their order.</returns>
    public abstract SqlFragment GetConstraintsQuery(ObjectName table);

    /// <summary>
    /// Gets a query for the foreign keys of a table.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <returns>The query. Its columns are the properties of <see cref="ForeignKeyRow"/>, the columns of a key are in their order.</returns>
    public abstract SqlFragment GetForeignKeysQuery(ObjectName table);

    /// <summary>
    /// Gets a query for the indexes of a table or view.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <returns>The query. Its columns are the properties of <see cref="IndexRow"/>, the columns of an index are in their order.</returns>
    public abstract SqlFragment GetIndexesQuery(ObjectName table);
}
