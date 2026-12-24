// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace YAF.Orm;

/// <summary>
/// The text around the numbers of an IN list, inside of the parentheses.
/// </summary>
/// <param name="Start">The text in front of the first number.</param>
/// <param name="Separator">The text between two numbers.</param>
/// <param name="End">The text behind the last number.</param>
public sealed record NumberListForm(string Start, string Separator, string End)
{
    /// <summary>
    /// Gets the form with commas only.
    /// </summary>
    public static NumberListForm Plain { get; } = new(string.Empty, ", ", string.Empty);
}
