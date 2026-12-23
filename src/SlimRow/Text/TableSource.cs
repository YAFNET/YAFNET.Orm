// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using SlimRow.Models;

namespace SlimRow.Text;

/// <summary>
/// A table in FROM or JOIN.
/// </summary>
internal sealed class TableSource(EntityModel model, string? alias) : SqlFragment
{
    public EntityModel Model => model;

    public string? Alias => alias;

    /// <summary>
    /// Gets the name that columns of the table have in front of them, not quoted.
    /// </summary>
    public string GetQualifier(Dialect dialect)
    {
        return alias ?? dialect.Naming.GetTableName(model.TableName);
    }

    internal override void WriteTo(SqlWriter writer)
    {
        writer.Write(writer.Dialect.QuoteTable(model));

        if (alias != null)
        {
            writer.Write(" AS ");
            writer.Write(writer.Dialect.QuoteName(alias));
        }
    }
}
