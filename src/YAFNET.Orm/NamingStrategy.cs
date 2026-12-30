// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Globalization;

namespace YAF.Orm;

/// <summary>
/// Decides the names in the database. The methods are called each time SQL is built, so the result can come from a configuration
/// that changes. An implementation must be thread-safe.
/// </summary>
public class NamingStrategy
{
    /// <summary>
    /// Gets the name of a table or view.
    /// </summary>
    /// <param name="name">The name of the class or its alias.</param>
    /// <returns>The name in the database, not quoted. By default it is not changed.</returns>
    public virtual string GetTableName(string name)
    {
        return name;
    }

    /// <summary>
    /// Gets the name of a column.
    /// </summary>
    /// <param name="name">The name of the property or its alias.</param>
    /// <returns>The name in the database, not quoted. By default it is not changed.</returns>
    public virtual string GetColumnName(string name)
    {
        return name;
    }

    /// <summary>
    /// Gets the schema of a table or view.
    /// </summary>
    /// <param name="tableName">The name of the class or its alias.</param>
    /// <returns>The schema, not quoted, or null for the default schema of the connection. By default it is null.</returns>
    public virtual string? GetSchema(string tableName)
    {
        return null;
    }

    /// <summary>
    /// Gets the name of an index.
    /// </summary>
    /// <param name="modelName">The name of the class.</param>
    /// <param name="columnName">The name of the column. For several columns it is their names with _ between them.</param>
    /// <param name="isUnique">True for a unique index.</param>
    /// <returns>The name, by default idx_{model}_{column} or uidx_{model}_{column} in lower case.</returns>
    public virtual string GetIndexName(string modelName, string columnName, bool isUnique)
    {
        return string.Format(CultureInfo.InvariantCulture, "{0}_{1}_{2}", isUnique ? "uidx" : "idx", modelName, columnName)
            .ToLowerInvariant();
    }
}
