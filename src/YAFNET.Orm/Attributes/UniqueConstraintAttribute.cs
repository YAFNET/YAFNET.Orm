// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;

namespace YAF.Orm.Attributes;

/// <summary>
/// A unique constraint on one or more columns.
/// </summary>
/// <param name="propertyNames">The names of the properties, in the order of the key.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class UniqueConstraintAttribute(params string[] propertyNames) : Attribute
{
    /// <summary>
    /// Gets the names of the properties.
    /// </summary>
    public IReadOnlyList<string> PropertyNames { get; } = propertyNames;
}
