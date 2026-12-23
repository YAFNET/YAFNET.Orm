// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;

using NUnit.Framework;

namespace SlimRow.Tests;

/// <summary>
/// The drivers of this project.
/// </summary>
public static class Drivers
{
    public static IReadOnlyList<SqliteDriver> All { get; } =
    [
        SqliteDriver.SystemData,
#if !NET481
        SqliteDriver.MicrosoftData
#endif
    ];

    public static IEnumerable<TestFixtureData> Fixtures()
    {
        foreach (var driver in All)
        {
            yield return new TestFixtureData(driver).SetArgDisplayNames(driver.Name);
        }
    }
}
