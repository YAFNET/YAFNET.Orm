// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;

namespace SlimRow.Text;

/// <summary>
/// Several fragments with a separator between them.
/// </summary>
internal sealed class CompositeFragment(IReadOnlyList<SqlFragment> parts, string separator) : SqlFragment
{
    internal override void WriteTo(SqlWriter writer)
    {
        for (var i = 0; i < parts.Count; i++)
        {
            if (i > 0)
            {
                writer.Write(separator);
            }

            parts[i].WriteTo(writer);
        }
    }
}
