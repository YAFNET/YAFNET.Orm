// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq;

using NUnit.Framework;

namespace YAF.Orm.Tests;

[TestFixture]
public class ValueTests
{
    private static readonly DateTime Date = new(2026, 12, 2, 5, 28, 40, DateTimeKind.Utc);

    private static readonly Guid Key = new("01234567-89ab-cdef-0123-456789abcdef");

    [TestCase("en-US")]
    [TestCase("fa-IR")]
    [TestCase("tr-TR")]
    [TestCase("de-DE")]
    public void Literals_Do_Not_Depend_On_The_Culture(string culture)
    {
        using var scope = new CultureScope(culture);

        Assert.Multiple(() =>
        {
            foreach (var dialect in Check.All)
            {
                Assert.That(dialect.QuoteValue(-1234567), Is.EqualTo("-1234567"));
                Assert.That(dialect.QuoteValue(1234.5m), Is.EqualTo("1234.5"));
                Assert.That(dialect.QuoteValue(5m), Is.EqualTo("5.0"));
                Assert.That(dialect.QuoteValue(1.5), Is.EqualTo("1.5E0"));
                Assert.That(dialect.QuoteValue(null), Is.EqualTo("NULL"));
                Assert.That(dialect.QuoteValue(DBNull.Value), Is.EqualTo("NULL"));
                Assert.That(dialect.QuoteValue(Level.Moderator), Is.EqualTo("2"));
            }

            Assert.That(Check.SqlServer.QuoteValue(Date.AddTicks(9760356)), Is.EqualTo("CAST('2026-12-02T05:28:40.977' AS DATETIME)"));
            Assert.That(Check.SqlServer.QuoteValue(Date.AddTicks(9789999)), Is.EqualTo("CAST('2026-12-02T05:28:40.980' AS DATETIME)"));
            Assert.That(Check.MySql.QuoteValue(Date.AddTicks(9760356)), Is.EqualTo("TIMESTAMP '2026-12-02 05:28:40'"));
            Assert.That(Check.PostgreSql.QuoteValue(Date.AddTicks(9760356)), Is.EqualTo("TIMESTAMP '2026-12-02 05:28:40.976035'"));
            Assert.That(Check.Sqlite.QuoteValue(Date.AddTicks(9760356)), Is.EqualTo("'2026-12-02 05:28:40.9760356Z'"));
            Assert.That(Check.Sqlite.ToParameterValue(Date.AddTicks(9760356)), Is.EqualTo("2026-12-02 05:28:40.9760356Z"));
        });
    }

    [Test]
    public void Sqlite_Date_Has_No_Zeros_At_The_End()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Check.Sqlite.ToParameterValue(Date), Is.EqualTo("2026-12-02 05:28:40Z"));
            Assert.That(Check.Sqlite.ToParameterValue(Date.AddMilliseconds(500)), Is.EqualTo("2026-12-02 05:28:40.5Z"));
        });
    }

    [TestCaseSource(typeof(Check), nameof(Check.Dialects))]
    public void Dates_Are_Utc(Dialect dialect)
    {
        var unspecified = DateTime.SpecifyKind(Date, DateTimeKind.Unspecified);

        Assert.Multiple(() =>
        {
            Assert.That(dialect.QuoteValue(Date.ToLocalTime()), Is.EqualTo(dialect.QuoteValue(Date)));
            Assert.That(dialect.QuoteValue(unspecified), Is.EqualTo(dialect.QuoteValue(Date)));
            Assert.That(dialect.QuoteValue(new DateTimeOffset(Date).ToOffset(TimeSpan.FromHours(3))), Is.EqualTo(dialect.QuoteValue(Date)));
            Assert.That(dialect.ToParameterValue(Date.ToLocalTime()), Is.EqualTo(dialect.ToParameterValue(Date)));
        });
    }

    [TestCase(DateTimeKind.Local)]
    [TestCase(DateTimeKind.Utc)]
    [TestCase(DateTimeKind.Unspecified)]
    public void Dates_Can_Be_Stored_As_Given(DateTimeKind kind)
    {
        var options = new DialectOptions { DateStyle = DateStyle.AsGiven };
        var date = DateTime.SpecifyKind(Date, kind);

        Assert.Multiple(() =>
        {
            Assert.That(new SqlServer.SqlServerDialect(options).QuoteValue(date), Is.EqualTo("CAST('2026-12-02T05:28:40.000' AS DATETIME)"));
            Assert.That(new SqlServer.SqlServerDialect(options).ToParameterValue(date), Is.EqualTo(Date));
            Assert.That(new MySql.MySqlDialect(options).ToParameterValue(date), Is.EqualTo(Date));
            Assert.That(new PostgreSQL.PostgreSqlDialect(options).ToParameterValue(date), Is.EqualTo(Date));
            Assert.That(new Sqlite.SqliteDialect(options).ToParameterValue(date), Is.EqualTo("2026-12-02 05:28:40"));
            Assert.That(new Sqlite.SqliteDialect(options).QuoteValue(date), Is.EqualTo("'2026-12-02 05:28:40'"));
        });
    }

    [Test]
    public void TimeSpan_Is_Its_Ticks()
    {
        foreach (var dialect in Check.All)
        {
            Assert.That(dialect.ToParameterValue(TimeSpan.FromHours(6)), Is.EqualTo(216000000000L));
            Assert.That(dialect.QuoteValue(TimeSpan.FromHours(-6)), Is.EqualTo("-216000000000"));
        }
    }

    [Test]
    public void PostgreSql_Date_Has_No_Kind()
    {
        // Npgsql writes the kind UTC as timestamp with time zone
        Assert.That(((DateTime)Check.PostgreSql.ToParameterValue(Date)!).Kind, Is.EqualTo(DateTimeKind.Unspecified));
    }

    [Test]
    public void MySql_Date_Has_No_Fraction()
    {
        Assert.That(Check.MySql.ToParameterValue(Date.AddTicks(9760356)), Is.EqualTo(Date));
    }

    [Test]
    public void Guid_Is_Written_In_The_Type_Of_The_Database()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Check.SqlServer.QuoteValue(Key), Is.EqualTo("CAST('01234567-89ab-cdef-0123-456789abcdef' AS UNIQUEIDENTIFIER)"));
            Assert.That(Check.MySql.QuoteValue(Key), Is.EqualTo("'01234567-89ab-cdef-0123-456789abcdef'"));
            Assert.That(Check.PostgreSql.QuoteValue(Key), Is.EqualTo("UUID '01234567-89ab-cdef-0123-456789abcdef'"));
            Assert.That(Check.Sqlite.QuoteValue(Key), Is.EqualTo("X'67452301AB89EFCD0123456789ABCDEF'"));
            Assert.That(Check.Sqlite.ToParameterValue(Key), Is.EqualTo(Key.ToByteArray()));
            Assert.That(Check.MySql.ToParameterValue(Key), Is.EqualTo("01234567-89ab-cdef-0123-456789abcdef"));
            Assert.That(Check.SqlServer.ToParameterValue(Key), Is.EqualTo(Key));
        });
    }

    [Test]
    public void Bool_And_Bytes()
    {
        byte[] bytes = [0, 171, 255];

        Assert.Multiple(() =>
        {
            Assert.That(Check.All.Select(dialect => dialect.QuoteValue(true)), Is.EqualTo(new[] { "1", "1", "TRUE", "1" }));
            Assert.That(Check.Sqlite.ToParameterValue(true), Is.EqualTo(1));
            Assert.That(Check.SqlServer.ToParameterValue(true), Is.True);
            Assert.That(
                Check.All.Select(dialect => dialect.QuoteValue(bytes)),
                Is.EqualTo(new[] { "0x00ABFF", "X'00ABFF'", @"BYTEA '\x00ABFF'", "X'00ABFF'" }));
        });
    }

    [Test]
    public void Enum_Is_Its_Number()
    {
        foreach (var dialect in Check.All)
        {
            Assert.That(dialect.ToParameterValue(UserFlags.Guest), Is.EqualTo(4));
        }
    }

    [Test]
    public void Text_Is_Quoted()
    {
        const string Text = @"it's a \ and $1 @p0 ";

        Assert.Multiple(() =>
        {
            Assert.That(Check.SqlServer.QuoteValue(Text), Is.EqualTo(@"N'it''s a \ and $1 @p0 '"));
            Assert.That(Check.MySql.QuoteValue(Text), Is.EqualTo(@"'it''s a \\ and $1 @p0 '"));
            Assert.That(Check.PostgreSql.QuoteValue(Text), Is.EqualTo(@"'it''s a \ and $1 @p0 '"));
            Assert.That(Check.Sqlite.QuoteValue(Text), Is.EqualTo(@"'it''s a \ and $1 @p0 '"));
        });
    }

    [Test]
    public void Names_Are_Quoted()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Check.SqlServer.QuoteName("a]b"), Is.EqualTo("[a]]b]"));
            Assert.That(Check.MySql.QuoteName("a`b"), Is.EqualTo("`a``b`"));
            Assert.That(Check.PostgreSql.QuoteName("a\"b"), Is.EqualTo("\"a\"\"b\""));
            Assert.That(Check.SqlServer.QuoteTable<User>(), Is.EqualTo("[dbo].[yaf_User]"));
            Assert.That(Check.PostgreSql.QuoteTable<User>(), Is.EqualTo("\"yaf_User\""));
            Assert.That(Check.PostgreSql.QuoteColumn<User>(x => x.ID, true), Is.EqualTo("\"yaf_User\".\"UserID\""));
            Assert.That(Check.SqlServer.From<User>().Column<Topic>(x => x.TopicName), Is.EqualTo("[Topic]"));
            Assert.That(Check.SqlServer.From<User>().Table<Topic>(), Is.EqualTo("[dbo].[yaf_Topic]"));
        });
    }

    [TestCaseSource(typeof(Check), nameof(Check.Dialects))]
    public void Unknown_Types_Are_Rejected(Dialect dialect)
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => dialect.QuoteValue(new Version(1, 0)), Throws.TypeOf<NotSupportedException>());
            Assert.That(() => dialect.ToParameterValue(new Version(1, 0)), Throws.TypeOf<NotSupportedException>());
            Assert.That(() => dialect.QuoteValue(double.NaN), Throws.TypeOf<NotSupportedException>());
        });
    }

    /// <summary>
    /// The types without a type in the database become a larger one.
    /// </summary>
    [Test]
    public void Small_And_Large_Numbers()
    {
        Assert.Multiple(() =>
        {
            foreach (var number in new object[] { (sbyte)5, (byte)5, (short)5, (ushort)5, 5u, 5L })
            {
                Assert.That(Check.Sqlite.QuoteValue(number), Is.EqualTo("5"), number.GetType().Name);
            }

            Assert.That(Check.Sqlite.QuoteValue(ulong.MaxValue), Is.EqualTo("18446744073709551615.0"));
            Assert.That(Check.Sqlite.QuoteValue(0.5f), Is.EqualTo("0.5E0"));
            Assert.That(Check.Sqlite.QuoteValue(1e300), Is.EqualTo("1E+300"));
            Assert.That(Check.Sqlite.QuoteValue('x'), Is.EqualTo("'x'"));
        });
    }

    [Test]
    public void The_Smallest_And_The_Largest_Date_Of_PostgreSql()
    {
        Assert.That(Check.PostgreSql.QuoteValue(DateTime.MinValue), Is.EqualTo("TIMESTAMP '-infinity'"));
        Assert.That(Check.PostgreSql.QuoteValue(DateTime.MaxValue), Is.EqualTo("TIMESTAMP 'infinity'"));
    }

    [Test]
    public void Names_Without_A_Strategy_Do_Not_Change()
    {
        Assert.That(new Sqlite.SqliteDialect().QuoteTable<Topic>(), Is.EqualTo("\"Topic\""));
        Assert.That(new SqlServer.SqlServerDialect().QuoteTable<Topic>(), Is.EqualTo("[Topic]"));
    }

    [Test]
    public void Server_Names()
    {
        Assert.That(
            Check.All.Select(dialect => dialect.ServerName),
            Is.EqualTo(new[] { "Microsoft SQL Server", "MySQL", "PostgreSQL", "SQLite" }));
    }
}
