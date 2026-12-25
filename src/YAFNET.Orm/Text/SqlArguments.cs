// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;

using YAF.Orm.Models;

namespace YAF.Orm.Text;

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

        if (parameters is IDictionary dictionary)
        {
            foreach (DictionaryEntry entry in dictionary)
            {
                var name = entry.Key as string ?? throw new ArgumentException("The keys of the parameters have to be strings.", nameof(parameters));
                Add(result, name.TrimStart('@'), entry.Value, entry.Value?.GetType() ?? typeof(object));
            }

            return result;
        }

        if (parameters is string or CancellationToken or IEnumerable || ValueNormalizer.IsSupported(parameters.GetType()))
        {
            throw new ArgumentException(
                $"The parameters of a SQL text are an object with a property for each name, or a dictionary, not a {parameters.GetType().Name}.",
                nameof(parameters));
        }

        foreach (var property in Properties.GetOrAdd(parameters.GetType(), FindProperties))
        {
            Add(result, property.Name, MemberReader.For(property)(parameters), property.PropertyType);
        }

        return result;
    }

    /// <summary>
    /// Finds the properties. If a class hides one of its base class with another type, both are reported, and its own one counts.
    /// </summary>
    private static PropertyInfo[] FindProperties(Type type)
    {
        return [.. type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.GetMethod is { IsPublic: true } && property.GetIndexParameters().Length == 0)
            .GroupBy(property => property.Name)
            .Select(group => group.Aggregate((first, second) => second.DeclaringType!.IsSubclassOf(first.DeclaringType!) ? second : first))];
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
