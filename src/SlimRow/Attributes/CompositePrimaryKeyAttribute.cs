// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;

namespace SlimRow.Attributes;

/// <summary>
/// The primary key of the table with several columns.
/// </summary>
/// <param name="propertyNames">The names of the properties, in the order of the key.</param>
[AttributeUsage(AttributeTargets.Class)]
public sealed class CompositePrimaryKeyAttribute(params string[] propertyNames) : Attribute
{
    /// <summary>
    /// Gets the names of the properties.
    /// </summary>
    public IReadOnlyList<string> PropertyNames { get; } = propertyNames;
}
