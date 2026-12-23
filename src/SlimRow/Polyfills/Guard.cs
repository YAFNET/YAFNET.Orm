// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

namespace SlimRow;

/// <summary>
/// Checks of arguments, the static methods of ArgumentNullException do not exist in .NET Framework.
/// </summary>
internal static class Guard
{
    public static T NotNull<T>(T? value, string name)
        where T : class
    {
        return value ?? throw new ArgumentNullException(name);
    }

    public static int NotNegative(int value, string name)
    {
        return value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(name, value, "The number must not be negative.");
    }
}
