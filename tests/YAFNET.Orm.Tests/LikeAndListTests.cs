// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

using NUnit.Framework;

using YAF.Orm.SqlServer;

namespace YAF.Orm.Tests;

[TestFixture]
public class LikeAndListTests
{
    [Test]
    public void Like_Uses_The_Operator_Without_Case()
    {
        Check.Where(q => q.Where(x => x.Name.Contains("a")), "[Name] LIKE @p0 ESCAPE '!'", postgreSql: "[Name] ILIKE @p0 ESCAPE '!'");
        Check.Where(q => q.Where(x => !x.Name.StartsWith("a")), "[Name] NOT LIKE @p0 ESCAPE '!'", postgreSql: "[Name] NOT ILIKE @p0 ESCAPE '!'");
        Assert.Multiple(() =>
        {
            Assert.That(Value(Check.Sqlite, q => q.Where(x => x.Name.StartsWith("a"))), Is.EqualTo("a%"));
            Assert.That(Value(Check.Sqlite, q => q.Where(x => x.Name.EndsWith("a"))), Is.EqualTo("%a"));
            Assert.That(Value(Check.Sqlite, q => q.Where(x => x.Name.Contains("a"))), Is.EqualTo("%a%"));
        });
    }

    [Test]
    public void Wildcards_In_The_Value_Are_Literal()
    {
        const string Text = "[SOLVED] 100%_!";

        Assert.Multiple(() =>
        {
            Assert.That(Value(Check.SqlServer, q => q.Where(x => x.Name.Contains(Text))), Is.EqualTo("%![SOLVED] 100!%!_!!%"));

            foreach (var dialect in Check.All.Skip(1))
            {
                Assert.That(Value(dialect, q => q.Where(x => x.Name.Contains(Text))), Is.EqualTo("%[SOLVED] 100!%!_!!%"));
            }
        });
    }

    [Test]
    public void Wildcards_In_A_Column_Are_Literal()
    {
        Check.Where(
            q => q.Where(x => x.Name.StartsWith(x.Email!)),
            string.Empty,
            sqlServer: "[Name] LIKE (REPLACE(REPLACE(REPLACE(REPLACE([Email], '!', '!!'), '%', '!%'), '_', '!_'), '[', '![') + '%') ESCAPE '!'",
            mySql: "[Name] LIKE (CONCAT(REPLACE(REPLACE(REPLACE([Email], '!', '!!'), '%', '!%'), '_', '!_'), '%')) ESCAPE '!'",
            postgreSql: "[Name] ILIKE (REPLACE(REPLACE(REPLACE([Email], '!', '!!'), '%', '!%'), '_', '!_') || '%') ESCAPE '!'",
            sqlite: "[Name] LIKE (REPLACE(REPLACE(REPLACE([Email], '!', '!!'), '%', '!%'), '_', '!_') || '%') ESCAPE '!'");
    }

    [Test]
    public void Changed_Case_Is_Invariant()
    {
        const string Text = "TITLE";

        using var scope = new CultureScope("tr-TR");

        Assert.Multiple(() =>
        {
            foreach (var dialect in Check.All)
            {
                Assert.That(Value(dialect, q => q.Where(x => x.Name.ToLower() == Text.ToLower())), Is.EqualTo("title"));
                Assert.That(Value(dialect, q => q.Where(x => x.Name.ToLower().Contains(Text.ToLower()))), Is.EqualTo("%title%"));
                Assert.That(Value(dialect, q => q.Where(x => x.Name == Text.ToLower())), Is.EqualTo("title"));
                Assert.That(Value(dialect, q => q.Where(x => x.Name == string.Join("-", new[] { Text }.Select(t => t.ToLower())))), Is.EqualTo("title"));
            }
        });
    }

    [Test]
    public void Changed_Case_Is_The_One_Of_The_Database()
    {
        const string Text = "ÄB";

        Assert.Multiple(() =>
        {
            // LOWER of SQLite only changes a to z
            Assert.That(Value(Check.Sqlite, q => q.Where(x => x.Name.ToLower() == Text.ToLower())), Is.EqualTo("Äb"));
            Assert.That(Value(Check.Sqlite, q => q.Where(x => x.Name == Text.ToLower())), Is.EqualTo("äb"));
            Assert.That(Value(Check.PostgreSql, q => q.Where(x => x.Name.ToLower() == Text.ToLower())), Is.EqualTo("äb"));
        });
    }

    [Test]
    public void In_Takes_All_Kinds_Of_Lists()
    {
        int[] array = [1, 2];
        var list = new List<int> { 1, 2 };
        IEnumerable<int> enumerable = list.Where(x => x > 0);
        var set = new HashSet<int>(array);
        IReadOnlyCollection<int> collection = array;

        Check.Where(q => q.Where(x => Sql.In(x.ID, array)), "[UserID] IN (@p0, @p1)");
        Check.Where(q => q.Where(x => Sql.In(x.ID, list)), "[UserID] IN (@p0, @p1)");
        Check.Where(q => q.Where(x => Sql.In(x.ID, enumerable)), "[UserID] IN (@p0, @p1)");
        Check.Where(q => q.Where(x => Sql.In(x.ID, 1, 2)), "[UserID] IN (@p0, @p1)");
        Check.Where(q => q.Where(x => Sql.In(x.RankID, list)), "[RankID] IN (@p0, @p1)");
        Check.Where(q => q.Where(x => array.Contains(x.ID)), "[UserID] IN (@p0, @p1)");
        Check.Where(q => q.Where(x => list.Contains(x.ID)), "[UserID] IN (@p0, @p1)");
        Check.Where(q => q.Where(x => enumerable.Contains(x.ID)), "[UserID] IN (@p0, @p1)");
        Check.Where(q => q.Where(x => collection.Contains(x.ID)), "[UserID] IN (@p0, @p1)");
        Check.Where(q => q.Where(x => set.Contains(x.ID)), "[UserID] IN (@p0, @p1)");
        Check.Where(q => q.Where(x => list.Contains(x.RankID!.Value)), "[RankID] IN (@p0, @p1)");
        Check.Where(q => q.Where(x => new[] { "a", "b" }.Contains(x.Name)), "[Name] IN (@p0, @p1)");
        Check.Where(q => q.Where(x => !list.Contains(x.ID)), "[UserID] NOT IN (@p0, @p1)");
        Check.Where(q => q.Where(x => Sql.In(1, x.ID, x.BoardID)), "@p0 IN ([UserID], [BoardID])");
    }

#if NET

    /// <summary>
    /// The compiler calls the operator that makes an array a span, an expression that is built by hand can have it as a conversion.
    /// </summary>
    [Test]
    public void An_Array_That_Is_Converted_To_A_Span()
    {
        var user = Expression.Parameter(typeof(User), "x");
        var span = Expression.Convert(
            Expression.Constant(new[] { 1, 2 }),
            typeof(ReadOnlySpan<int>),
            typeof(ReadOnlySpan<int>).GetMethod("op_Implicit", [typeof(int[])]));
        var contains = new Func<ReadOnlySpan<int>, int, bool>(MemoryExtensions.Contains).Method;
        var condition = Expression.Lambda<Func<User, bool>>(Expression.Call(contains, span, Expression.Property(user, nameof(User.ID))), user);

        Check.Where(q => q.Where(condition), "[UserID] IN (@p0, @p1)");
    }

#endif

    [Test]
    public void Empty_List_Has_No_Rows()
    {
        var empty = new List<int>();

        Check.Where(q => q.Where(x => Sql.In(x.ID, empty)), "1 = 0");
        Check.Where(q => q.Where(x => !Sql.In(x.ID, empty)), "1 = 1");
        Check.Where(q => q.Where(x => x.BoardID == 1 && !empty.Contains(x.ID)), "[BoardID] = @p0");
        Check.Where(q => q.Where(x => x.BoardID == 1 || empty.Contains(x.ID)), "[BoardID] = @p0");
    }

    [Test]
    public void Null_In_A_List_Is_Found()
    {
        int?[] ids = [1, null];
        int?[] nothing = [null];

        Check.Where(q => q.Where(x => ids.Contains(x.RankID)), "[RankID] IN (@p0) OR [RankID] IS NULL");
        Check.Where(q => q.Where(x => !ids.Contains(x.RankID)), "NOT ([RankID] IN (@p0) OR [RankID] IS NULL)");
        Check.Where(q => q.Where(x => nothing.Contains(x.RankID)), "[RankID] IS NULL");
    }

    [Test]
    public void Missing_List_Is_An_Error()
    {
        List<int>? ids = null;

        Assert.That(() => Check.Sqlite.From<User>().Where(x => Sql.In(x.ID, ids!)), Throws.ArgumentNullException);
    }

    [TestCaseSource(typeof(Check), nameof(Check.Dialects))]
    public void More_Integers_Than_Parameters_Are_Numbers(Dialect dialect)
    {
        var ids = Enumerable.Range(-1, Check.PreferredParameters(dialect) + 1).ToArray();
        var fitting = ids.Skip(2).ToArray();
        var query = dialect.From<User>().Where(x => x.Name == "a" && Sql.In(x.ID, ids)).ToSql();
        var fittingQuery = dialect.From<User>().Where(x => x.Name == "a" && Sql.In(x.ID, fitting)).ToSql();

        Assert.Multiple(() =>
        {
            Assert.That(Check.Values(query), Is.EqualTo(new object[] { "a" }));
            Assert.That(query.Text, Does.Contain(" IN ((-1), 0, 1, 2, "));
            Assert.That(fittingQuery.Parameters, Has.Count.EqualTo(Check.PreferredParameters(dialect)));
        });
    }

    [Test]
    public void Very_Many_Integers_Are_A_Table_On_Sql_Server()
    {
        string Text(Dialect dialect, int count)
        {
            var ids = Enumerable.Range(1, count).ToArray();

            return dialect.From<User>().Where(x => Sql.In(x.ID, ids)).ToSql().Text;
        }

        Assert.Multiple(() =>
        {
            Assert.That(Text(Check.SqlServer, 1000), Does.Contain(" IN (1, 2, 3, "));
            Assert.That(Text(Check.SqlServer, 1001), Does.Contain(" IN (SELECT [number] FROM (VALUES (1), (2), ").And.EndsWith(", (1001)) AS [numbers] ([number]))"));
            Assert.That(Text(Check.MySql, 1001), Does.Contain(" IN (1, 2, 3, "));
        });
    }

    /// <summary>
    /// All long lists have the same text. Short ones keep their parameters.
    /// </summary>
    [Test]
    public void Many_Integers_Are_One_Parameter_Since_Sql_Server_2016()
    {
        const string Query = " IN (SELECT [value] FROM OPENJSON(@p0) WITH ([value] INT '$') WHERE [value] IS NOT NULL)";

        var dialect = Check.NewSqlServer(SqlServerVersion.Sql2016);
        SqlStatement Ids(int count) => dialect.From<User>().Where(x => Sql.In(x.ID, Enumerable.Range(-1, count).ToArray())).ToSql();

        Assert.Multiple(() =>
        {
            Assert.That(Ids(99).Parameters, Has.Count.EqualTo(99));
            Assert.That(Ids(100).Text, Does.EndWith(Query));
            Assert.That(Ids(100).Parameters.Single().Value, Is.EqualTo("[" + string.Join(",", Enumerable.Range(-1, 100)) + "]"));
            Assert.That(Ids(20000).Text, Is.EqualTo(Ids(100).Text));

            var levels = Enumerable.Repeat(Level.Member, 100).ToArray();
            Assert.That(dialect.From<Attachment>().Where(x => Sql.In(x.Rights, Enumerable.Repeat((UserFlags?)UserFlags.Guest, 100))).ToSql().Parameters.Single().Value, Does.StartWith("[4,4,"));
            Assert.That(dialect.From<User>().Where(x => Sql.In(x.Level, levels)).ToSql().Parameters, Has.Count.EqualTo(100), "names");

            var numbers = Enumerable.Range(1, 100).Select(x => (long)x).ToArray();
            Assert.That(dialect.From<Attachment>().Where(x => Sql.In(x.Bytes, numbers)).ToSql().Text, Does.Contain("[value] INT '$'"));
            numbers[5] = 5000000000;
            Assert.That(dialect.From<Attachment>().Where(x => Sql.In(x.Bytes, numbers)).ToSql().Text, Does.Contain("[value] BIGINT '$'"));

            // the text has to contain the values
            Assert.That(dialect.From<User>().Where(x => Sql.In(x.ID, Enumerable.Range(1, 200).ToArray())).ToInlineSql(), Does.Contain(" IN (1, 2, 3, "));
        });
    }

    [TestCaseSource(typeof(Check), nameof(Check.Dialects))]
    public void Too_Many_Texts_Are_An_Error(Dialect dialect)
    {
        var names = Enumerable.Range(0, dialect.MaxParameters + 1).Select(x => x.ToString()).ToArray();
        var query = dialect.From<User>().Where(x => Sql.In(x.Name, names));

        Assert.That(() => query.ToSql(), Throws.TypeOf<NotSupportedException>().With.Message.Contains(dialect.MaxParameters.ToString()));
    }

    private static object? Value(Dialect dialect, Func<Query<User>, Query<User>> add)
    {
        return Check.Values(add(dialect.From<User>()).ToSql()).Single();
    }
}
