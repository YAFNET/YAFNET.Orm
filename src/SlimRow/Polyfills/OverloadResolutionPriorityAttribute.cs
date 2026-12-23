// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

#if NET481

namespace System.Runtime.CompilerServices;

/// <summary>
/// The compiler finds this attribute by its name, .NET Framework does not have it. It prefers the overload with the highest number.
/// </summary>
/// <param name="priority">The priority, 0 without the attribute.</param>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Constructor | AttributeTargets.Property, Inherited = false)]
internal sealed class OverloadResolutionPriorityAttribute(int priority) : Attribute
{
    public int Priority => priority;
}

#endif
