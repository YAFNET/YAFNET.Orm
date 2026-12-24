// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

namespace YAF.Orm.Attributes;

/// <summary>
/// The length of a string column.
/// </summary>
/// <param name="length">The largest number of characters.</param>
[AttributeUsage(AttributeTargets.Property)]
public sealed class StringLengthAttribute(int length) : Attribute
{
    /// <summary>
    /// Gets the largest number of characters.
    /// </summary>
    public int Length { get; } = length;
}
