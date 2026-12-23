// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Globalization;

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

    [TestCase("minute", "2026-12-02 10:00:00Z", "2026-12-02 12:05:00Z", 125)]
    [TestCase("minute", "2026-12-02 10:00:00Z", "2026-12-02 12:04:59.999Z", 124)]
    [TestCase("minute", "2026-12-02 12:05:00Z", "2026-12-02 10:00:00.5Z", -124)]
    [TestCase("day", "2026-12-02 23:00:00Z", "2026-12-03 01:00:00Z", 0)]
    [TestCase("day", "2026-12-02 23:00:00Z", "2026-12-04 23:00:00Z", 2)]
    [TestCase("day", "2026-02-28 00:00:00.1234567Z", "2026-03-01 00:00:00.1234567Z", 1)]
    public void Date_Diff_On_Sqlite(string part, string from, string to, int expected)
    {
        using var database = new SqliteDatabase();
        var sql = Check.Sqlite.DateDiff(part, $"'{from}'", $"'{to}'");

        Assert.That(database.Read("SELECT " + sql)[0][0], Is.EqualTo(expected));
    }

    [Test]
    public void Utc_Now_On_Sqlite_Is_A_Stored_Date()
    {
        using var database = new SqliteDatabase();
        var text = (string)database.Read("SELECT " + Check.Sqlite.UtcNow)[0][0]!;
        var date = DateTime.ParseExact(text, "yyyy-MM-dd HH:mm:ss.FFFFFFF'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

        Assert.That(date, Is.EqualTo(DateTime.UtcNow).Within(TimeSpan.FromMinutes(1)));
    }

    [Test]
    public void Flag_Condition_On_Sqlite()
    {
        using var database = new SqliteDatabase();

        Assert.That(
            database.Read($"SELECT {Check.Sqlite.FlagCondition("6 & 4")}, {Check.Sqlite.FlagCondition("6 & 1")}")[0],
            Is.EqualTo(new object[] { 1, 0 }));
    }
}
