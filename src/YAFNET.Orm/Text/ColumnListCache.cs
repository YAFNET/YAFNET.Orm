// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

using YAF.Orm.Models;

namespace YAF.Orm.Text;

/// <summary>
/// The SQL for all columns of an entity with its table in front of them. There is one text for each entity; the one for a table with an
/// alias is not kept, because there can be any number of names.
/// </summary>
internal sealed class ColumnListCache
{
    private readonly ConcurrentDictionary<EntityModel, ColumnList> lists = new();

    public ColumnList Get(Dialect dialect, TableSource source)
    {
        var qualifier = source.GetQualifier(dialect);

        if (source.Alias != null)
        {
            return Build(dialect, source.Model, qualifier);
        }

        // a naming strategy can give the table or a column another name later
        if (!this.lists.TryGetValue(source.Model, out var known) || known.Qualifier != qualifier || !HasSameNames(dialect, source.Model, known.Names))
        {
            known = Build(dialect, source.Model, qualifier);
            this.lists[source.Model] = known;
        }

        return known;
    }

    private static bool HasSameNames(Dialect dialect, EntityModel model, IReadOnlyList<string> names)
    {
        for (var i = 0; i < names.Count; i++)
        {
            if (names[i] != dialect.Naming.GetColumnName(model.Columns[i].Name))
            {
                return false;
            }
        }

        return true;
    }

    private static ColumnList Build(Dialect dialect, EntityModel model, string qualifier)
    {
        var start = dialect.QuoteName(qualifier) + ".";

        return new ColumnList(
            qualifier,
            string.Join(", ", model.Columns.Select(column => start + dialect.QuoteColumn(column))),
            [.. model.Columns.Select(column => dialect.Naming.GetColumnName(column.Name))]);
    }
}
