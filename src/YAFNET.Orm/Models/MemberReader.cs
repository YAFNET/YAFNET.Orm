// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Concurrent;
using System.Linq.Expressions;
using System.Reflection;

namespace YAF.Orm.Models;

/// <summary>
/// Reads fields and properties with compiled delegates. A delegate is compiled once per member.
/// </summary>
internal static class MemberReader
{
    private static readonly ConcurrentDictionary<MemberInfo, Func<object?, object?>> Readers = new();

    /// <summary>
    /// Gets the delegate that reads a field or property; its argument is the instance, or null for a static member.
    /// </summary>
    public static Func<object?, object?> For(MemberInfo member)
    {
        return Readers.GetOrAdd(member, Compile);
    }

    private static Func<object?, object?> Compile(MemberInfo member)
    {
        var instance = Expression.Parameter(typeof(object), "instance");

        var isStatic = member is FieldInfo field ? field.IsStatic : ((PropertyInfo)member).GetGetMethod(true)!.IsStatic;

        var access = Expression.MakeMemberAccess(
            isStatic ? null : Expression.Convert(instance, member.DeclaringType!),
            member);

        return Expression.Lambda<Func<object?, object?>>(Expression.Convert(access, typeof(object)), instance).Compile();
    }
}
