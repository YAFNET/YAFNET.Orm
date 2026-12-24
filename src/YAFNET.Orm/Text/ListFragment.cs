// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;

namespace YAF.Orm.Text;

/// <summary>
/// The values of an IN list, without the parentheses around them.
/// </summary>
internal sealed class ListFragment(IReadOnlyList<SqlFragment> items) : SqlFragment
{
    internal override void WriteTo(SqlWriter writer)
    {
        writer.WriteList(items);
    }
}
