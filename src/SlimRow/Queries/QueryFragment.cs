// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using SlimRow.Text;

namespace SlimRow.Queries;

/// <summary>
/// A whole query with its comments, or the query that counts its rows.
/// </summary>
internal sealed class QueryFragment(QueryState query, bool isCount) : SqlFragment
{
    internal override void WriteTo(SqlWriter writer)
    {
        QueryRenderer.WriteTags(writer, query);

        if (isCount)
        {
            QueryRenderer.WriteCount(writer, query);
        }
        else
        {
            QueryRenderer.Write(writer, query, false);
        }
    }
}
