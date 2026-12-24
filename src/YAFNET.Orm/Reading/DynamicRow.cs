// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;
using System.Dynamic;

namespace YAF.Orm.Reading;

/// <summary>
/// Creates rows for a result without a class.
/// </summary>
internal static class DynamicRow
{
    /// <summary>
    /// Creates an object that can be used as dynamic and as a dictionary. If a name is there more than once, the first column is used.
    /// </summary>
    public static object Create(string[] names, object?[] values)
    {
        var row = new ExpandoObject();
        IDictionary<string, object?> properties = row;

        for (var i = 0; i < names.Length; i++)
        {
            if (!properties.ContainsKey(names[i]))
            {
                properties.Add(names[i], values[i]);
            }
        }

        return row;
    }
}
