// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

namespace YAF.Orm.Attributes;

/// <summary>
/// Another name for the table (on a class) or the column (on a property). The name of a table is not inherited.
/// </summary>
/// <param name="name">The name in the database.</param>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Property)]
public sealed class AliasAttribute(string name) : Attribute
{
    /// <summary>
    /// Gets the name in the database.
    /// </summary>
    public string Name { get; } = name;
}
