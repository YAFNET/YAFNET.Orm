// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using SlimRow.Attributes;
using SlimRow.Models;

namespace SlimRow.Reading;

/// <summary>
/// Finds the properties of a class for the columns of a result. The class does not have to be a table.
/// </summary>
internal static class ResultProperties
{
    private static readonly ConcurrentDictionary<Type, List<PropertyInfo>> Properties = new();

    /// <summary>
    /// Finds the property for each column by name, without case. The name of the column of a property comes before the name of the
    /// property itself. If a name is in the result more than once, the first column is used.
    /// </summary>
    /// <returns>The property of each column, or null for a column without one.</returns>
    public static PropertyInfo?[] Match(Type type, string[] names, NamingStrategy naming)
    {
        var properties = Properties.GetOrAdd(type, Find);
        var result = new PropertyInfo?[names.Length];

        var byColumn = new Dictionary<string, PropertyInfo>(StringComparer.OrdinalIgnoreCase);
        var byName = new Dictionary<string, PropertyInfo>(StringComparer.OrdinalIgnoreCase);

        foreach (var property in properties)
        {
            Add(byColumn, naming.GetColumnName(property.GetCustomAttribute<AliasAttribute>(true)?.Name ?? property.Name), property);
            Add(byName, property.Name, property);
        }

        var used = new HashSet<PropertyInfo>();
        Assign(byColumn);
        Assign(byName);

        return used.Count > 0
            ? result
            : throw new InvalidOperationException($"None of the columns {string.Join(", ", names)} belongs to a property of {type}.");

        void Assign(Dictionary<string, PropertyInfo> candidates)
        {
            for (var i = 0; i < names.Length; i++)
            {
                if (result[i] == null && candidates.TryGetValue(names[i], out var property) && used.Add(property))
                {
                    result[i] = property;
                }
            }
        }
    }

    private static void Add(Dictionary<string, PropertyInfo> properties, string name, PropertyInfo property)
    {
        if (!properties.ContainsKey(name))
        {
            properties.Add(name, property);
        }
    }

    private static List<PropertyInfo> Find(Type type)
    {
        return
        [
            .. EntityModelBuilder.FindProperties(type).Where(property =>
                property.SetMethod is { IsPublic: true }
                && !Attribute.IsDefined(property, typeof(IgnoreAttribute), true)
                && !Attribute.IsDefined(property, typeof(ReferenceAttribute), true))
        ];
    }
}
