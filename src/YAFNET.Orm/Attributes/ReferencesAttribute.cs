// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

namespace YAF.Orm.Attributes;

/// <summary>
/// A foreign key to the primary key of another model.
/// </summary>
/// <param name="type">The referenced model.</param>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ReferencesAttribute(Type type) : Attribute
{
    /// <summary>
    /// Gets the referenced model.
    /// </summary>
    public Type Type { get; } = type;
}
