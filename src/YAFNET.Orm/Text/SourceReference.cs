// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq;

namespace YAF.Orm.Text;

/// <summary>
/// Says which table of a query a column belongs to.
/// </summary>
internal sealed class SourceReference
{
    private readonly TableSource? source;

    private readonly Type type;

    private readonly int ordinal;

    private readonly string? alias;

    private readonly bool isOuter;

    private SourceReference(TableSource? source, Type type, int ordinal, string? alias, bool isOuter)
    {
        this.source = source;
        this.type = type;
        this.ordinal = ordinal;
        this.alias = alias;
        this.isOuter = isOuter;
    }

    /// <summary>
    /// A table that is already known.
    /// </summary>
    public static SourceReference To(TableSource source)
    {
        return new SourceReference(source, source.Model.Type, 0, null, false);
    }

    /// <summary>
    /// The table with the given position under the tables of the same class.
    /// </summary>
    public static SourceReference To(Type type, int ordinal, bool isOuter)
    {
        return new SourceReference(null, type, ordinal, null, isOuter);
    }

    /// <summary>
    /// The table with the given alias.
    /// </summary>
    public SourceReference WithAlias(string name)
    {
        return new SourceReference(null, this.type, 0, name, this.isOuter);
    }

    /// <summary>
    /// Finds the alias or name of the table, not quoted.
    /// </summary>
    public string Resolve(SqlWriter writer)
    {
        if (this.source != null)
        {
            return this.source.GetQualifier(writer.Dialect);
        }

        // only a query and a statement for a table have columns
        var scope = writer.Scope!;

        if (!this.isOuter)
        {
            return this.Find(scope, writer.Dialect)
                   ?? throw new InvalidOperationException($"{this} is not part of the query. Add it with Join, or use Sql.Outer for a table of the outer query.");
        }

        for (var outer = scope.Outer; outer != null; outer = outer.Outer)
        {
            if (this.Find(outer, writer.Dialect) is { } qualifier)
            {
                EnsureVisible(qualifier, scope, outer, writer.Dialect);

                return qualifier;
            }
        }

        throw new InvalidOperationException($"{this} is not part of an outer query. Sql.Outer can only be used in a query that is inside of another one.");
    }

    public override string ToString()
    {
        return this.alias == null ? this.type.Name : $"{this.type.Name} with the alias '{this.alias}'";
    }

    /// <summary>
    /// A table of the inner query with the same name hides the one of the outer query, the database would compare the wrong rows.
    /// </summary>
    private static void EnsureVisible(string qualifier, SourceScope inner, SourceScope outer, Dialect dialect)
    {
        for (var scope = inner; scope != outer; scope = scope.Outer!)
        {
            if (scope.Sources.Any(other => string.Equals(other.GetQualifier(dialect), qualifier, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException($"'{qualifier}' is used in the outer and in the inner query. Give one of them an alias.");
            }
        }
    }

    private string? Find(SourceScope scope, Dialect dialect)
    {
        if (this.alias != null)
        {
            var named = scope.Sources.FirstOrDefault(other => other.Alias == this.alias);

            if (named != null && named.Model.Type != this.type)
            {
                throw new InvalidOperationException($"The alias '{this.alias}' belongs to {named.Model.Name}, not to {this.type.Name}.");
            }

            // the tables of a join as text are not known
            return named != null || scope.HasTextJoin ? this.alias : null;
        }

        var matches = 0;

        for (var i = 0; i < scope.Sources.Count; i++)
        {
            var candidate = scope.Sources[i];

            if (candidate.Model.Type != this.type)
            {
                continue;
            }

            if (matches == this.ordinal)
            {
                return candidate.GetQualifier(dialect);
            }

            matches++;
        }

        return matches == 0
            ? null
            : throw new InvalidOperationException($"The lambda uses {this.type.Name} {this.ordinal + 1} times, the query has it {matches} times.");
    }
}
