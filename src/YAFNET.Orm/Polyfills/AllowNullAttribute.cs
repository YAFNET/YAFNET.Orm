// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

#if NET481

namespace System.Diagnostics.CodeAnalysis;

/// <summary>
/// Allows null for a property that never returns it. .NET Framework does not have the attribute.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Parameter | AttributeTargets.Property)]
internal sealed class AllowNullAttribute : Attribute;

#endif
