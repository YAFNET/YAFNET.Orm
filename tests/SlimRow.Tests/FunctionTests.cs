// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

using NUnit.Framework;

namespace SlimRow.Tests;

/// <summary>
/// The SQL functions for texts of the application.
/// </summary>
[TestFixture]
public class FunctionTests
{
    [Test]
    public void Functions()
    {
        Check.Sql(d => d.IsNull("a", "0"), "COALESCE(a, 0)");
        Check.Sql(d => d.FlagCondition("a & 4"), "((a & 4) <> 0)", sqlServer: "CAST((a & 4) AS BIT)");
        Check.Sql(
            d => d.UtcNow,
            string.Empty,
            sqlServer: "GETUTCDATE()",
            mySql: "UTC_TIMESTAMP()",
            postgreSql: "(CURRENT_TIMESTAMP AT TIME ZONE 'UTC')",
            sqlite: "(RTRIM(RTRIM(STRFTIME('%Y-%m-%d %H:%M:%f', 'now'), '0'), '.') || 'Z')");
    }

    [TestCaseSource(typeof(Check), nameof(Check.Dialects))]
    public void Date_Diff_Knows_The_Parts(Dialect dialect)
    {
        Assert.Multiple(() =>
        {
            Assert.That(dialect.DateDiff("dd", "a", "b"), Is.EqualTo(dialect.DateDiff("Day", "a", "b")));
            Assert.That(dialect.DateDiff("minute", "a", "b"), Is.Not.EqualTo(dialect.DateDiff("day", "a", "b")));
            Assert.That(() => dialect.DateDiff("month", "a", "b"), Throws.TypeOf<NotSupportedException>().With.Message.Contains("month"));
        });
    }
}
