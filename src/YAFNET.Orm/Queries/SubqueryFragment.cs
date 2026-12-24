// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using YAF.Orm.Text;

namespace YAF.Orm.Queries;

/// <summary>
/// A query inside of another one, without parentheses. Its parameters are numbered together with those of the outer query.
/// </summary>
internal sealed class SubqueryFragment(QueryState query, bool isList) : SqlFragment
{
    internal override void WriteTo(SqlWriter writer)
    {
        QueryRenderer.WriteSubquery(writer, query, isList);
    }
}
