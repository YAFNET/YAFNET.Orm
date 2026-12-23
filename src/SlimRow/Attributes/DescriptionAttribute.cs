// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

namespace SlimRow.Attributes;

/// <summary>
/// The text that describes a migration.
/// </summary>
/// <param name="text">The description.</param>
[AttributeUsage(AttributeTargets.Class)]
public sealed class DescriptionAttribute(string text) : Attribute
{
    /// <summary>
    /// Gets the description.
    /// </summary>
    public string Text { get; } = text;
}
