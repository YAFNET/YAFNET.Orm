// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;

namespace YAF.Orm.Text;

/// <summary>
/// The tables of a query while its text is written, and the query around it.
/// </summary>
internal sealed class SourceScope(IReadOnlyList<TableSource> sources, bool hasTextJoin, SourceScope? outer)
{
    public IReadOnlyList<TableSource> Sources => sources;

    public bool HasTextJoin => hasTextJoin;

    public SourceScope? Outer => outer;

    /// <summary>
    /// Two tables with the same name can't be told apart.
    /// </summary>
    public void EnsureUniqueNames(Dialect dialect)
    {
        for (var i = 1; i < sources.Count; i++)
        {
            for (var j = 0; j < i; j++)
            {
                var name = sources[i].GetQualifier(dialect);

                if (string.Equals(name, sources[j].GetQualifier(dialect), StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException($"'{name}' is in the query more than once. Give one of the tables an alias.");
                }
            }
        }
    }
}
