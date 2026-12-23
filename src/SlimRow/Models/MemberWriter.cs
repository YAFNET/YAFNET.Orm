// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Concurrent;
using System.Linq.Expressions;
using System.Reflection;

namespace SlimRow.Models;

/// <summary>
/// Sets properties with compiled delegates. A delegate is compiled once per property.
/// </summary>
internal static class MemberWriter
{
    private static readonly ConcurrentDictionary<PropertyInfo, Action<object, object?>> Writers = new();

    /// <summary>
    /// Gets the delegate that sets a property; its arguments are the instance and the value.
    /// </summary>
    public static Action<object, object?> For(PropertyInfo property)
    {
        return Writers.GetOrAdd(property, Compile);
    }

    private static Action<object, object?> Compile(PropertyInfo property)
    {
        var instance = Expression.Parameter(typeof(object), "instance");
        var value = Expression.Parameter(typeof(object), "value");

        return Expression.Lambda<Action<object, object?>>(
            Expression.Assign(
                Expression.Property(Expression.Convert(instance, property.DeclaringType!), property),
                Expression.Convert(value, property.PropertyType)),
            instance,
            value).Compile();
    }
}
