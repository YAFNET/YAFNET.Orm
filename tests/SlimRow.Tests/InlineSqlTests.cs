// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

namespace SlimRow.Tests;

[TestFixture]
public class InlineSqlTests
{
    [Test]
    public void More_Than_Ten_Values()
    {
        var ids = Enumerable.Range(100, 12).ToArray();

        Check.Sql(
            d => d.From<Forum>().Where(x => Sql.In(x.ID, ids)).Select("1").ToInlineSql(),
            "SELECT 1 FROM [dbo].[yaf_Forum] WHERE [yaf_Forum].[ForumID] IN (100, 101, 102, 103, 104, 105, 106, 107, 108, 109, 110, 111)");
    }

    [Test]
    public void Text_That_Looks_Like_A_Parameter_Is_Not_Changed()
    {
        const string Condition = "x::text = '@p0' AND y = '@id' AND z = @id";

        Assert.Multiple(() =>
        {
            foreach (var dialect in Check.All)
            {
                var query = dialect.From<Forum>().Where(Condition, new { id = 5, text = "wrong" }).And(x => x.Name == "@p0 $1 $&").Select("1");

                Assert.That(query.ToInlineSql(), Does.Contain("(x::text = '@p0' AND y = '@id' AND z = 5) AND "));
                Assert.That(query.ToInlineSql(), Does.EndWith("'@p0 $1 $&'"));
                Assert.That(query.ToSql().Text, Does.Contain("(x::text = '@p0' AND y = '@id' AND z = @p0) AND "));
                Assert.That(Check.Values(query.ToSql()), Is.EqualTo(new object[] { 5, "@p0 $1 $&" }));
            }
        });
    }

    [Test]
    public void Quotes_And_Backslashes()
    {
        const string Text = @"O'Neil \' OR 1=1 --";

        Check.Sql(
            d => d.From<Forum>().Where(x => x.Name == Text).Select("1").ToInlineSql(),
            @"SELECT 1 FROM [dbo].[yaf_Forum] WHERE [yaf_Forum].[Name] = 'O''Neil \'' OR 1=1 --'",
            sqlServer: @"SELECT 1 FROM [dbo].[yaf_Forum] WHERE [yaf_Forum].[Name] = N'O''Neil \'' OR 1=1 --'",
            mySql: @"SELECT 1 FROM [dbo].[yaf_Forum] WHERE [yaf_Forum].[Name] = 'O''Neil \\'' OR 1=1 --'");
    }

    /// <summary>
    /// SQL Server would remove the backslash and the line break.
    /// </summary>
    [Test]
    public void A_Backslash_Before_A_Line_Break_Is_Not_A_Continuation()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Check.SqlServer.QuoteValue("a\\\r\nb"), Is.EqualTo("N'a\\\\\r\n\r\nb'"));
            Assert.That(Check.SqlServer.QuoteValue("a\\\nb"), Is.EqualTo("N'a\\\\\n\nb'"));
            Assert.That(Check.SqlServer.QuoteValue("a\\\rb"), Is.EqualTo("N'a\\\\\rb'"));
            Assert.That(Check.SqlServer.QuoteValue("a\\b\n"), Is.EqualTo("N'a\\b\n'"));
            Assert.That(Check.Sqlite.QuoteValue("a\\\nb"), Is.EqualTo("'a\\\nb'"));
        });
    }

    [Test]
    public void Negative_Numbers_Do_Not_Start_A_Comment()
    {
        var number = -5;

        Check.Sql(
            d => d.From<Forum>().Where(x => x.ID - number == 1).Select("1").ToInlineSql(),
            "SELECT 1 FROM [dbo].[yaf_Forum] WHERE [yaf_Forum].[ForumID] - (-5) = 1");
    }

    [Test]
    public void Parameters_In_Text()
    {
        var parameters = new Dictionary<string, object?> { ["a"] = 1, ["@ab"] = "x", ["n"] = null };

        Check.Sql(
            d => d.From<Forum>().Where("@a = @ab OR @A = @n OR @other = @@a OR a@a = 1 -- @a", parameters).Select("1").ToSql().Text,
            "SELECT 1 FROM [dbo].[yaf_Forum] WHERE @p0 = @p1 OR @p0 = @p2 OR @other = @@a OR a@a = 1 -- @a",
            mySql: "SELECT 1 FROM [dbo].[yaf_Forum] WHERE @p0 = @p1 OR @p0 = NULL OR @other = @@a OR a@a = 1 -- @a");
    }

    [Test]
    public void Syntax_Of_The_Databases_Is_Known()
    {
        var parameters = new { a = 1 };

        Assert.Multiple(() =>
        {
            Assert.That(Text(Check.SqlServer, "[@a] = '''@a' /* /* @a */ @a */ + @a"), Is.EqualTo("[@a] = '''@a' /* /* @a */ @a */ + 1"));
            Assert.That(Text(Check.MySql, @"'\'@a' = `@a` -@a--@a # @a"), Is.EqualTo(@"'\'@a' = `@a` -1--1 # @a"));
            Assert.That(Text(Check.MySql, "/* /* @a */ @a"), Is.EqualTo("/* /* @a */ 1"));
            Assert.That(Text(Check.PostgreSql, @"$$ @a $$ || $x$ $$ @a $x$ || E'\'@a' || '\' || @a # @a"), Is.EqualTo(@"$$ @a $$ || $x$ $$ @a $x$ || E'\'@a' || '\' || 1 # 1"));
            Assert.That(Text(Check.Sqlite, "\"@a\" = `@a` -- @a\n@a"), Is.EqualTo("\"@a\" = `@a` -- @a\n1"));
        });

        string Text(Dialect dialect, string sql)
        {
            var text = dialect.From<Forum>().Where(sql, parameters).Select("1").ToInlineSql();

            return text.Substring(text.IndexOf(" WHERE ", System.StringComparison.Ordinal) + 7);
        }
    }
}
