// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

namespace SlimRow.Attributes;

/// <summary>
/// A foreign key to the primary key of another model, with a rule for deleted rows.
/// </summary>
/// <param name="type">The referenced model.</param>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ForeignKeyAttribute(Type type) : Attribute
{
    /// <summary>
    /// Gets the referenced model.
    /// </summary>
    public Type Type { get; } = type;

    /// <summary>
    /// Gets or sets the rule for a deleted row of the referenced table, for example CASCADE.
    /// </summary>
    public string? OnDelete { get; set; }
}
