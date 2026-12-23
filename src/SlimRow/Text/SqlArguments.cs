// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using SlimRow.Models;

namespace SlimRow.Text;

/// <summary>
/// Reads the parameters of a SQL text from an anonymous object or a dictionary.
/// </summary>
internal static class SqlArguments
{
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> Properties = new();

    public static Dictionary<string, ParameterFragment> Read(object parameters)
    {
        var result = new Dictionary<string, ParameterFragment>(StringComparer.OrdinalIgnoreCase);

        if (parameters is IEnumerable<KeyValuePair<string, object?>> pairs)
        {
            foreach (var pair in pairs)
            {
                Add(result, pair.Key.TrimStart('@'), pair.Value, pair.Value?.GetType() ?? typeof(object));
            }

            return result;
        }

        foreach (var property in Properties.GetOrAdd(parameters.GetType(), FindProperties))
        {
            Add(result, property.Name, MemberReader.For(property)(parameters), property.PropertyType);
        }

        return result;
    }

    private static PropertyInfo[] FindProperties(Type type)
    {
        return [.. type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.GetMethod is { IsPublic: true } && property.GetIndexParameters().Length == 0)];
    }

    private static void Add(Dictionary<string, ParameterFragment> result, string name, object? value, Type type)
    {
        if (value != null && !ValueNormalizer.IsSupported(value.GetType()))
        {
            throw new NotSupportedException($"The parameter {name} has the type {value.GetType()}, this can't be used in SQL.");
        }

        result.Add(name, new ParameterFragment(value, type, isNamed: true));
    }
}
