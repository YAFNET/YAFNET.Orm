// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using SlimRow.Text;

namespace SlimRow.Queries;

/// <summary>
/// The DELETE for the rows of a query, with its comments. The query has only conditions.
/// </summary>
internal sealed class DeleteFragment(QueryState query) : SqlFragment
{
    internal override void WriteTo(SqlWriter writer)
    {
        QueryRenderer.WriteTags(writer, query);
        QueryRenderer.WriteDelete(writer, query);
    }
}
