// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;

namespace YAF.Orm.Attributes;

/// <summary>
/// An index on several columns. A class can have more than one.
/// </summary>
/// <param name="propertyNames">The names of the properties, in the order of the index.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class CompositeIndexAttribute(params string[] propertyNames) : Attribute
{
    /// <summary>
    /// Gets the names of the properties.
    /// </summary>
    public IReadOnlyList<string> PropertyNames { get; } = propertyNames;

    /// <summary>
    /// Gets or sets a value indicating whether the index is unique.
    /// </summary>
    public bool Unique { get; set; }
}
