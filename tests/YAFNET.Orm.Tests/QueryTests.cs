// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

using YAF.Orm.SqlServer;

namespace YAF.Orm.Tests;

/// <summary>
/// The SQL of whole queries.
/// </summary>
[TestFixture]
public class QueryTests
{
    private const string Users = " FROM [dbo].[yaf_User]";

    [Test]
    public void All_Columns_Of_The_Main_Table()
    {
        Check.Sql(
            d => d.From<Forum>().ToSql().Text,
            "SELECT [yaf_Forum].[ForumID], [yaf_Forum].[ParentID], [yaf_Forum].[Name] FROM [dbo].[yaf_Forum]");
        Check.Sql(
            d => d.From<Forum>("f").Where(x => x.ID == 1).ToSql().Text,
            "SELECT [f].[ForumID], [f].[ParentID], [f].[Name] FROM [dbo].[yaf_Forum] AS [f] WHERE [f].[ForumID] = @p0");
    }

    /// <summary>
    /// The text of the columns is kept, but not longer than the names.
    /// </summary>
    [Test]
    public void The_Name_Of_A_Table_Changes()
    {
        var naming = new TestNaming(null);
        var dialect = new Sqlite.SqliteDialect(new DialectOptions { Naming = naming });

        foreach (var prefix in new[] { "a_", "a_", "b_", "a_" })
        {
            naming.Prefix = prefix;
            Assert.That(
                dialect.From<Forum>().ToSql().Text,
                Is.EqualTo("SELECT \"x_Forum\".\"ForumID\", \"x_Forum\".\"ParentID\", \"x_Forum\".\"Name\" FROM \"x_Forum\"".Replace("x_", prefix)));
        }

        Assert.That(dialect.From<Forum>("f").ToSql().Text, Does.StartWith("SELECT \"f\".\"ForumID\","));
        Assert.That(dialect.From<Forum>("g").ToSql().Text, Does.StartWith("SELECT \"g\".\"ForumID\","));
    }

    [Test]
    public void Joins()
    {
        Check.Sql(
            d => d.From<Topic>()
                .Join<User>((t, u) => u.ID == t.UserID)
                .LeftJoin<User, UserForum>((u, a) => a.UserID == u.ID)
                .Where<Topic, User>((t, u) => t.ForumID == 3 && (u.Flags & 4) != 4)
                .OrderByDescending(t => t.LastPosted)
                .ThenBy<User>(u => u.Name)
                .Select<Topic, User>((t, u) => new { t.ID, t.TopicName, UserName = u.Name, u.Flags })
                .ToSql().Text.Replace("CAST(", string.Empty).Replace(" AS SIGNED)", string.Empty),
            "SELECT [yaf_Topic].[TopicID] AS [ID], [yaf_Topic].[Topic] AS [TopicName], [yaf_User].[Name] AS [UserName], [yaf_User].[Flags]"
            + " FROM [dbo].[yaf_Topic] INNER JOIN [dbo].[yaf_User] ON [yaf_User].[UserID] = [yaf_Topic].[UserID]"
            + " LEFT JOIN [dbo].[yaf_UserForum] ON [yaf_UserForum].[UserID] = [yaf_User].[UserID]"
            + " WHERE [yaf_Topic].[ForumID] = @p0 AND ([yaf_User].[Flags] & @p1) <> @p2"
            + " ORDER BY [yaf_Topic].[LastPosted] DESC, [yaf_User].[Name]",
            sqlite: "SELECT [yaf_Topic].[TopicID] AS [ID], [yaf_Topic].[Topic] AS [TopicName], [yaf_User].[Name] AS [UserName], [yaf_User].[Flags]"
            + " FROM [dbo].[yaf_Topic] INNER JOIN [dbo].[yaf_User] ON [yaf_User].[UserID] = [yaf_Topic].[UserID]"
            + " LEFT JOIN [dbo].[yaf_UserForum] ON [yaf_UserForum].[UserID] = [yaf_User].[UserID]"
            + " WHERE [yaf_Topic].[ForumID] = @p0 AND ([yaf_User].[Flags] & @p1) <> @p2"
            + " ORDER BY RTRIM([yaf_Topic].[LastPosted], 'Z') DESC, [yaf_User].[Name]");
    }

    [Test]
    public void Right_And_Cross_Join()
    {
        Check.Sql(
            d => d.From<Topic>()
                .RightJoin<Forum>((t, f) => f.ID == t.ForumID)
                .RightJoin<Forum, Forum>((f, p) => p.ID == f.ParentID, "parent")
                .CrossJoin<User>()
                .CrossJoin<User>("other")
                .Select("1").ToSql().Text,
            "SELECT 1 FROM [dbo].[yaf_Topic] RIGHT JOIN [dbo].[yaf_Forum] ON [yaf_Forum].[ForumID] = [yaf_Topic].[ForumID]"
            + " RIGHT JOIN [dbo].[yaf_Forum] AS [parent] ON [parent].[ForumID] = [yaf_Forum].[ParentID]"
            + " CROSS JOIN [dbo].[yaf_User] CROSS JOIN [dbo].[yaf_User] AS [other]");
        Assert.That(
            () => Check.Sqlite.From<User>().CrossJoin<User>().ToSql(),
            Throws.InvalidOperationException.With.Message.Contains("alias"));
    }

    [Test]
    public void Full_Join()
    {
        foreach (var dialect in Check.All.Where(dialect => dialect.Kind != DatabaseKind.MySql))
        {
            Assert.That(
                dialect.From<Topic>()
                    .FullJoin<Forum>((t, f) => f.ID == t.ForumID)
                    .FullJoin<Forum, Forum>((f, p) => p.ID == f.ParentID, "parent")
                    .Select("1").ToSql().Text.Replace('[', '"').Replace(']', '"').Replace("\"dbo\".", string.Empty),
                Is.EqualTo("SELECT 1 FROM \"yaf_Topic\" FULL JOIN \"yaf_Forum\" ON \"yaf_Forum\".\"ForumID\" = \"yaf_Topic\".\"ForumID\""
                           + " FULL JOIN \"yaf_Forum\" AS \"parent\" ON \"parent\".\"ForumID\" = \"yaf_Forum\".\"ParentID\""));
        }

        Assert.Multiple(() =>
        {
            Assert.That(
                () => Check.MySql.From<Topic>().FullJoin<Forum>((t, f) => f.ID == t.ForumID),
                Throws.TypeOf<NotSupportedException>().With.Message.EqualTo("MySQL has no FULL JOIN."));
            Assert.That(() => Check.MySql.From<Topic>().FullJoin<Topic, Forum>((t, f) => f.ID == t.ForumID), Throws.TypeOf<NotSupportedException>());
        });
    }

    [Test]
    public void The_Average_Of_Integers_Has_A_Fraction()
    {
        const string Decimals = "AVG([yaf_User].[Points]) AS [Points]" + Users;

        Check.Sql(
            d => d.From<User>().Select(x => new { ID = Sql.Avg(x.ID), Points = Sql.Avg(x.Points) }).ToSql().Text,
            string.Empty,
            sqlServer: "SELECT AVG(CAST([yaf_User].[UserID] AS FLOAT)) AS [ID], " + Decimals,
            mySql: "SELECT AVG(([yaf_User].[UserID] + 0E0)) AS [ID], " + Decimals,
            postgreSql: "SELECT AVG(CAST([yaf_User].[UserID] AS DOUBLE PRECISION)) AS [ID], " + Decimals,
            sqlite: "SELECT AVG(CAST([yaf_User].[UserID] AS REAL)) AS [ID], " + Decimals);
    }

    [Test]
    public void Joined_Texts_Of_A_Group()
    {
        var separator = "', \\";
        SqlStatement Build(Dialect dialect) => dialect.From<User>().Select(x => new { Names = Sql.Join(x.Name, separator) }).ToSql();

        Check.Sql(
            d => d.Kind == DatabaseKind.SqlServer ? string.Empty : Build(d).Text,
            string.Empty,
            mySql: "SELECT GROUP_CONCAT([yaf_User].[Name] SEPARATOR ''', \\\\') AS [Names]" + Users,
            postgreSql: "SELECT STRING_AGG([yaf_User].[Name], @p0) AS [Names]" + Users,
            sqlite: "SELECT GROUP_CONCAT([yaf_User].[Name], @p0) AS [Names]" + Users);

        Assert.Multiple(() =>
        {
            Assert.That(
                Build(Check.NewSqlServer(SqlServerVersion.Sql2017)).Text,
                Does.StartWith("SELECT STRING_AGG(CAST([yaf_User].[Name] AS NVARCHAR(MAX)), @p0) AS [Names]"));
            Assert.That(() => Build(Check.SqlServer), Throws.TypeOf<NotSupportedException>().With.Message.Contains("Microsoft SQL Server has Sql.Join"));
            Assert.That(() => Build(Check.NewSqlServer(SqlServerVersion.Sql2016)), Throws.TypeOf<NotSupportedException>());
            Assert.That(() => Check.PostgreSql.From<User>().Select(x => Sql.Join(x.Name, x.Email!)).ToSql(), Throws.TypeOf<NotSupportedException>());
        });
    }

    [Test]
    public void Self_Join_By_Position_And_By_Alias()
    {
        const string Expected = "SELECT [yaf_Forum].[Name], [parent].[Name] AS [Parent] FROM [dbo].[yaf_Forum]"
                                + " LEFT JOIN [dbo].[yaf_Forum] AS [parent] ON [parent].[ForumID] = [yaf_Forum].[ParentID] WHERE [parent].[Name] = @p0";

        Check.Sql(
            d => d.From<Forum>()
                .LeftJoin<Forum>((f, p) => p.ID == f.ParentID, "parent")
                .Where(f => Sql.Alias(f.Name, "parent") == "a")
                .Select(f => new { f.Name, Parent = Sql.Alias(f.Name, "parent") })
                .ToSql().Text,
            Expected);
        Check.Sql(
            d => d.From<Forum>()
                .LeftJoin<Forum>((f, p) => p.ID == f.ParentID, "parent")
                .Where<Forum, Forum>((f, p) => p.Name == "a")
                .Select<Forum, Forum>((f, p) => new { f.Name, Parent = p.Name })
                .ToSql().Text,
            Expected);
    }

    [Test]
    public void Wrong_Tables_Are_An_Error()
    {
        Assert.Multiple(() =>
        {
            Assert.That(
                () => Check.Sqlite.From<Topic>().Where<User>(u => u.ID == 1).ToSql(),
                Throws.InvalidOperationException.With.Message.Contains("User is not part of the query"));
            Assert.That(
                () => Check.Sqlite.From<Forum>().Join<Forum>((a, b) => a.ID == b.ParentID).ToSql(),
                Throws.InvalidOperationException.With.Message.Contains("alias"));
            Assert.That(
                () => Check.Sqlite.From<Forum>().Where(x => Sql.Alias(x.ID, "x") == 1).ToSql(),
                Throws.InvalidOperationException.With.Message.Contains("'x'"));
            Assert.That(
                () => Check.Sqlite.From<Forum>().Where<Forum, Forum>((a, b) => b.ID == 1).ToSql(),
                Throws.InvalidOperationException);
        });
    }

    [Test]
    public void Join_As_Text()
    {
        Check.Sql(
            d => d.From<Topic>()
                .RawJoin("INNER JOIN x AS " + d.QuoteName("u") + " ON 1 = @one", new { one = 1 })
                .Where<User>(u => Sql.Alias(u.Name, "u") == "a")
                .Select("1").ToSql().Text,
            "SELECT 1 FROM [dbo].[yaf_Topic] INNER JOIN x AS [u] ON 1 = @p0 WHERE [u].[Name] = @p1");
    }

    [Test]
    public void Whole_Entities_In_A_Projection()
    {
        Check.Sql(
            d => d.From<Forum>().LeftJoin<Forum>((f, p) => p.ID == f.ParentID, "p").Select<Forum, Forum>((forum, parent) => new { forum, parent }).ToSql().Text,
            "SELECT [yaf_Forum].[ForumID], [yaf_Forum].[ParentID], [yaf_Forum].[Name], [p].[ForumID], [p].[ParentID], [p].[Name]"
            + " FROM [dbo].[yaf_Forum] LEFT JOIN [dbo].[yaf_Forum] AS [p] ON [p].[ForumID] = [yaf_Forum].[ParentID]");
    }

    [Test]
    public void Projections()
    {
        Check.Sql(
            d => d.From<User>().Select(x => new User { Name = x.Email!, Flags = x.Flags }).ToSql().Text,
            "SELECT [yaf_User].[Email] AS [Name], [yaf_User].[Flags]" + Users);
        Check.Sql(
            d => d.From<User>().Select(x => x.ID).ToSql().Text,
            "SELECT [yaf_User].[UserID]" + Users);
        Check.Sql(
            d => d.From<User>().Select(x => new { x.IsActive, IsNew = x.ID > 5, Fixed = 3, Nothing = (string?)null, Text = Sql.Raw<int>("1 + 1") }).ToSql().Text,
            "SELECT [yaf_User].[IsActive], CASE WHEN [yaf_User].[UserID] > @p0 THEN 1 ELSE 0 END AS [IsNew], @p1 AS [Fixed], NULL AS [Nothing], 1 + 1 AS [Text]" + Users,
            postgreSql: "SELECT [yaf_User].[IsActive], CASE WHEN [yaf_User].[UserID] > @p0 THEN TRUE ELSE FALSE END AS [IsNew], @p1 AS [Fixed], NULL AS [Nothing], 1 + 1 AS [Text]" + Users);
        Check.Sql(d => d.From<User>().Select("a, b").ToSql().Text, "SELECT a, b" + Users);
        Check.Sql(
            d => d.From<User>().SelectDistinct(x => x.Name).ToSql().Text,
            "SELECT DISTINCT [yaf_User].[Name]" + Users);
    }

    [Test]
    public void Second_Select_Replaces_The_First()
    {
        Check.Sql(
            d =>
            {
                var query = d.From<User>().Where(x => x.ID == 1).SelectDistinct(x => x.Name);
                query.Select(x => Sql.Count("1")).ToSql();

                return query.Select(x => x.Email).ToSql().Text;
            },
            "SELECT [yaf_User].[Email]" + Users + " WHERE [yaf_User].[UserID] = @p0");
    }

    [Test]
    public void Groups_And_Aggregates()
    {
        Check.Sql(
            d => d.From<User>()
                .GroupBy(x => new { x.BoardID, x.Name })
                .Having(x => Sql.Count("*") > 5)
                .OrderByDescending(x => Sql.Max(x.Joined))
                .Select(x => new
                {
                    x.BoardID,
                    Count = Sql.Count("1"),
                    Names = Sql.CountDistinct(x.Name),
                    WithMail = Sql.Count(x.Email),
                    Last = Sql.Max(x.Joined),
                    First = Sql.Min(x.Joined),
                    Points = Sql.Sum(x.Points)
                }).ToSql().Text,
            "SELECT [yaf_User].[BoardID], COUNT(1) AS [Count], COUNT(DISTINCT [yaf_User].[Name]) AS [Names], COUNT([yaf_User].[Email]) AS [WithMail],"
            + " MAX([yaf_User].[Joined]) AS [Last], MIN([yaf_User].[Joined]) AS [First], SUM([yaf_User].[Points]) AS [Points]" + Users
            + " GROUP BY [yaf_User].[BoardID], [yaf_User].[Name] HAVING COUNT(*) > @p0 ORDER BY MAX([yaf_User].[Joined]) DESC",
            sqlite: "SELECT [yaf_User].[BoardID], COUNT(1) AS [Count], COUNT(DISTINCT [yaf_User].[Name]) AS [Names], COUNT([yaf_User].[Email]) AS [WithMail],"
            + " MAX(RTRIM([yaf_User].[Joined], 'Z')) || 'Z' AS [Last], MIN(RTRIM([yaf_User].[Joined], 'Z')) || 'Z' AS [First], SUM([yaf_User].[Points]) AS [Points]" + Users
            + " GROUP BY [yaf_User].[BoardID], [yaf_User].[Name] HAVING COUNT(*) > @p0 ORDER BY RTRIM(MAX(RTRIM([yaf_User].[Joined], 'Z')) || 'Z', 'Z') DESC");
        Check.Sql(
            d => d.From<Topic>().Join<User>((t, u) => t.UserID == u.ID).GroupBy<Topic, User>((t, u) => new { t.ForumID, u.Name }).Select("1").ToSql().Text,
            "SELECT 1 FROM [dbo].[yaf_Topic] INNER JOIN [dbo].[yaf_User] ON [yaf_Topic].[UserID] = [yaf_User].[UserID] GROUP BY [yaf_Topic].[ForumID], [yaf_User].[Name]");
    }

    [Test]
    public void Max_Of_A_Bool_Is_Done_With_A_Number()
    {
        Check.Sql(
            d => d.From<User>().Select(x => new { Any = Sql.Max(x.IsActive) }).ToSql().Text,
            "SELECT CASE WHEN MAX(CASE WHEN [yaf_User].[IsActive] = 1 THEN 1 ELSE 0 END) = 1 THEN 1 ELSE 0 END AS [Any]" + Users,
            postgreSql: "SELECT CASE WHEN MAX(CASE WHEN [yaf_User].[IsActive] THEN 1 ELSE 0 END) = 1 THEN TRUE ELSE FALSE END AS [Any]" + Users);
    }

    [Test]
    public void Equal_Expressions_Have_The_Same_Parameter_In_A_Group()
    {
        var statement = Check.SqlServer.From<User>()
            .Where(x => x.ID != 4)
            .GroupBy(x => x.Flags & 4)
            .OrderBy(x => x.Flags & 4)
            .Select(x => new { Flag = x.Flags & 4, Count = Sql.Count("1") }).ToSql();

        Assert.Multiple(() =>
        {
            Assert.That(
                statement.Text,
                Is.EqualTo("SELECT [yaf_User].[Flags] & @p0 AS [Flag], COUNT(1) AS [Count]" + Users
                           + " WHERE [yaf_User].[UserID] <> @p1 GROUP BY [yaf_User].[Flags] & @p0 ORDER BY [yaf_User].[Flags] & @p0"));
            Assert.That(Check.Values(statement), Is.EqualTo(new object[] { 4, 4 }));
        });
    }

    [Test]
    public void Paging()
    {
        const string Select = "SELECT [yaf_User].[Name]" + Users + " ORDER BY [yaf_User].[Name]";

        Check.Sql(d => Names(d).Take(10).ToSql().Text, Select + " LIMIT @p0", sqlServer: "SELECT TOP (@p0) [yaf_User].[Name]" + Users + " ORDER BY [yaf_User].[Name]", sqlite: Select + " LIMIT 10");
        Check.Sql(d => Names(d).Take(1).ToSql().Text, Select + " LIMIT 1", sqlServer: "SELECT TOP (1) [yaf_User].[Name]" + Users + " ORDER BY [yaf_User].[Name]");
        Check.Sql(
            d => Names(d).Limit(20, 10).ToSql().Text,
            Select + " LIMIT @p0 OFFSET @p1",
            sqlServer: Select + " OFFSET @p0 ROWS FETCH NEXT @p1 ROWS ONLY",
            sqlite: Select + " LIMIT 10 OFFSET 20");
        Check.Sql(
            d => Names(d).Skip(20).ToSql().Text,
            string.Empty,
            sqlServer: Select + " OFFSET @p0 ROWS",
            mySql: Select + " LIMIT 18446744073709551615 OFFSET @p0",
            postgreSql: Select + " OFFSET @p0",
            sqlite: Select + " LIMIT -1 OFFSET 20");
        Check.Sql(d => Names(d).Skip(0).ToSql().Text, Select);
        Check.Sql(
            d => Names(d).Skip(20).Take(0).ToInlineSql(),
            Select + " LIMIT 0 OFFSET 20",
            sqlServer: "SELECT TOP (0) [yaf_User].[Name]" + Users + " ORDER BY [yaf_User].[Name]");
        Check.Sql(
            d => Names(d).SelectDistinct().Limit(5).ToSql().Text,
            "SELECT DISTINCT [yaf_User].[Name]" + Users + " ORDER BY [yaf_User].[Name] LIMIT @p0",
            sqlServer: "SELECT DISTINCT TOP (@p0) [yaf_User].[Name]" + Users + " ORDER BY [yaf_User].[Name]",
            sqlite: "SELECT DISTINCT [yaf_User].[Name]" + Users + " ORDER BY [yaf_User].[Name] LIMIT 5");

        Assert.That(() => Check.Sqlite.From<User>().Skip(-1), Throws.TypeOf<ArgumentOutOfRangeException>());

        static Query<User> Names(Dialect dialect) => dialect.From<User>().OrderBy(x => x.Name).Select(x => x.Name);
    }

    [Test]
    public void Skip_Without_Order_Gets_A_Valid_One_On_Sql_Server()
    {
        var query = Check.SqlServer.From<User>().Skip(5);

        Assert.Multiple(() =>
        {
            Assert.That(Order(query), Is.EqualTo("[yaf_User].[UserID]"));
            Assert.That(Order(query.Clone().Select(x => x.Name)), Is.EqualTo("[yaf_User].[UserID]"));
            Assert.That(Order(query.Clone().SelectDistinct(x => new { x.Name, x.Email })), Is.EqualTo("1, 2"));
            Assert.That(Order(query.Clone().GroupBy(x => x.Name).Select(x => new { x.Name, C = Sql.Count("1") })), Is.EqualTo("[yaf_User].[Name]"));
            Assert.That(Order(query.Clone().Select(x => Sql.Count("1"))), Is.EqualTo("1"));
            Assert.That(Order(query.Clone().Select("Name")), Is.EqualTo("1"));
            Assert.That(Order(Check.SqlServer.From<UserForum>().Skip(5)), Is.EqualTo("[yaf_UserForum].[UserID], [yaf_UserForum].[ForumID]"));
            Assert.That(Order(Check.SqlServer.From<NoKey>().Skip(5)), Is.EqualTo("(SELECT NULL)"));
        });

        static string Order(Query query)
        {
            var text = query.ToSql().Text;
            var start = text.IndexOf(" ORDER BY ", StringComparison.Ordinal) + 10;

            return text.Substring(start, text.IndexOf(" OFFSET", StringComparison.Ordinal) - start);
        }
    }

    [Test]
    public void Tag_Stays_In_Front()
    {
        Check.Sql(
            d => d.From<Forum>().Tag("first\r\nDROP TABLE x").Take(1).Select(x => x.ID).ToSql().Text,
            "-- first\n-- \n-- DROP TABLE x\nSELECT [yaf_Forum].[ForumID] FROM [dbo].[yaf_Forum] LIMIT 1",
            sqlServer: "-- first\n-- \n-- DROP TABLE x\nSELECT TOP (1) [yaf_Forum].[ForumID] FROM [dbo].[yaf_Forum]");
    }

    [Test]
    public void Clone_Is_Independent()
    {
        var query = Check.Sqlite.From<User>().Where(x => x.ID == 1);
        var text = query.ToSql().Text;
        query.Clone().Where(x => x.ID == 2).Join<Topic>((u, t) => t.UserID == u.ID).OrderBy(x => x.ID).GroupBy(x => x.ID).Tag("a").Take(1).Select("1");

        Assert.That(query.ToSql().Text, Is.EqualTo(text));
    }

    [Test]
    public void Union()
    {
        Check.Sql(
            d => d.From<User>().Where(x => x.ID == 1).Select(x => new { x.ID, x.Name })
                .UnionAll(d.From<User>().Where(x => x.ID == 2).OrderBy(x => x.Name).Select(x => new { x.ID, x.Name }))
                .OrderByDescending(x => x.Name).Take(3).ToSql().Text,
            "SELECT [yaf_User].[UserID] AS [ID], [yaf_User].[Name]" + Users + " WHERE [yaf_User].[UserID] = @p0 UNION ALL"
            + " SELECT [yaf_User].[UserID] AS [ID], [yaf_User].[Name]" + Users + " WHERE [yaf_User].[UserID] = @p1 ORDER BY 2 DESC LIMIT @p2",
            sqlServer: "SELECT [yaf_User].[UserID] AS [ID], [yaf_User].[Name]" + Users + " WHERE [yaf_User].[UserID] = @p0 UNION ALL"
            + " SELECT [yaf_User].[UserID] AS [ID], [yaf_User].[Name]" + Users + " WHERE [yaf_User].[UserID] = @p1 ORDER BY 2 DESC OFFSET @p2 ROWS FETCH NEXT @p3 ROWS ONLY",
            sqlite: "SELECT [yaf_User].[UserID] AS [ID], [yaf_User].[Name]" + Users + " WHERE [yaf_User].[UserID] = @p0 UNION ALL"
            + " SELECT [yaf_User].[UserID] AS [ID], [yaf_User].[Name]" + Users + " WHERE [yaf_User].[UserID] = @p1 ORDER BY 2 DESC LIMIT 3");
        Check.Sql(
            d => d.From<User>().Select(x => x.ID).UnionAll(d.From<User>().Select(x => x.ID).OrderBy(x => x.ID).Take(2)).ToSql().Text,
            "SELECT [yaf_User].[UserID]" + Users + " UNION ALL SELECT * FROM (SELECT [yaf_User].[UserID]" + Users + " ORDER BY [yaf_User].[UserID] LIMIT @p0) AS [q]",
            sqlServer: "SELECT [yaf_User].[UserID]" + Users + " UNION ALL SELECT * FROM (SELECT TOP (@p0) [yaf_User].[UserID]" + Users + " ORDER BY [yaf_User].[UserID]) AS [q]",
            sqlite: "SELECT [yaf_User].[UserID]" + Users + " UNION ALL SELECT * FROM (SELECT [yaf_User].[UserID]" + Users + " ORDER BY [yaf_User].[UserID] LIMIT 2) AS [q]");

        var union = Check.SqlServer.From<User>().Select(x => x.ID).UnionAll(Check.SqlServer.From<User>().Select(x => x.ID));

        Assert.Multiple(() =>
        {
            Assert.That(() => union.Where(x => x.ID == 1), Throws.InvalidOperationException);
            Assert.That(() => union.Clone().OrderBy(x => x.Name).ToSql(), Throws.InvalidOperationException.With.Message.Contains("not selected"));
            Assert.That(union.Clone().Take(0).ToSql().Text, Does.EndWith(" ORDER BY 1 OFFSET 9223372036854775807 ROWS"));
        });
    }

    [Test]
    public void Row_Count()
    {
        Check.Sql(
            d => d.From<User>().Where(x => x.ID > 1).OrderBy(x => x.Name).ToCountSql().Text,
            "SELECT COUNT(*)" + Users + " WHERE [yaf_User].[UserID] > @p0");
        Check.Sql(
            d => d.From<User>().OrderBy(x => x.Name).SelectDistinct(x => x.Name).ToCountSql().Text,
            "SELECT COUNT(*) FROM (SELECT DISTINCT [yaf_User].[Name]" + Users + ") AS [q]");
        Check.Sql(
            d => d.From<User>().GroupBy(x => x.Name).Select(x => Sql.Count("1")).ToCountSql().Text,
            "SELECT COUNT(*) FROM (SELECT COUNT(1) AS [c0]" + Users + " GROUP BY [yaf_User].[Name]) AS [q]");
        Check.Sql(
            d => d.From<User>().Select(x => x.ID).Take(5).ToCountSql().Text,
            "SELECT COUNT(*) FROM (SELECT [yaf_User].[UserID]" + Users + " LIMIT @p0) AS [q]",
            sqlServer: "SELECT COUNT(*) FROM (SELECT TOP (@p0) [yaf_User].[UserID]" + Users + ") AS [q]",
            sqlite: "SELECT COUNT(*) FROM (SELECT [yaf_User].[UserID]" + Users + " LIMIT 5) AS [q]");
        Check.Sql(
            d => d.From<Forum>().Join<Forum>((a, b) => a.ID == b.ParentID, "b").Select<Forum, Forum>((a, b) => new { A = a.Name, B = b.Name, C = b.ParentID, b }).Take(5).ToCountSql().Text,
            "SELECT COUNT(*) FROM (SELECT [yaf_Forum].[Name] AS [A], [b].[Name] AS [B], [b].[ParentID] AS [C], [b].[ForumID], [b].[ParentID], [b].[Name] FROM [dbo].[yaf_Forum]"
            + " INNER JOIN [dbo].[yaf_Forum] AS [b] ON [yaf_Forum].[ForumID] = [b].[ParentID] LIMIT @p0) AS [q]",
            sqlServer: "SELECT COUNT(*) FROM (SELECT TOP (@p0) [yaf_Forum].[Name] AS [A], [b].[Name] AS [B], [b].[ParentID] AS [C], [b].[ForumID], [b].[ParentID], [b].[Name] FROM [dbo].[yaf_Forum]"
            + " INNER JOIN [dbo].[yaf_Forum] AS [b] ON [yaf_Forum].[ForumID] = [b].[ParentID]) AS [q]",
            sqlite: "SELECT COUNT(*) FROM (SELECT [yaf_Forum].[Name] AS [A], [b].[Name] AS [B], [b].[ParentID] AS [C], [b].[ForumID], [b].[ParentID], [b].[Name] FROM [dbo].[yaf_Forum]"
            + " INNER JOIN [dbo].[yaf_Forum] AS [b] ON [yaf_Forum].[ForumID] = [b].[ParentID] LIMIT 5) AS [q]");
    }

    [Test]
    public void Paging_Of_A_Union_Inside_Of_A_Query_Is_Around_The_Union()
    {
        const string Names = "SELECT [yaf_User].[Name]" + Users;

        // SQL Server ignores OFFSET and FETCH of a union in a table expression
        Check.Sql(
            d => d.From<User>().Select(x => x.Name).UnionAll(d.From<User>().Select(x => x.Name)).OrderByDescending(x => x.Name).Take(3).ToCountSql().Text,
            "SELECT COUNT(*) FROM (SELECT * FROM (" + Names + " UNION ALL " + Names + ") AS [u] ORDER BY 1 DESC LIMIT @p0) AS [q]",
            sqlServer: "SELECT COUNT(*) FROM (SELECT TOP (@p0) * FROM (" + Names + " UNION ALL " + Names + ") AS [u] ORDER BY 1 DESC) AS [q]",
            sqlite: "SELECT COUNT(*) FROM (SELECT * FROM (" + Names + " UNION ALL " + Names + ") AS [u] ORDER BY 1 DESC LIMIT 3) AS [q]");
    }

    [Test]
    public void Row_Count_Gives_Equal_Columns_Different_Names()
    {
        var statement = Check.Sqlite.From<Forum>().Join<Forum>((a, b) => a.ID == b.ParentID, "b").Select<Forum, Forum>((a, b) => new { a, b }).Take(5).ToCountSql();

        Assert.That(statement.Text, Does.Contain("\"b\".\"ForumID\" AS \"c3\", \"b\".\"ParentID\" AS \"c4\", \"b\".\"Name\" AS \"c5\""));
    }

    [Test]
    public void Parameters_Of_A_Text_Are_Not_A_Single_Value()
    {
        object[] values = [5, "a", new[] { 1, 2 }, Guid.Empty, default(System.Threading.CancellationToken)];

        Assert.Multiple(() =>
        {
            foreach (var value in values)
            {
                Assert.That(() => Check.Sqlite.From<User>().Where("1 = @p", value), Throws.ArgumentException, value.ToString());
            }
        });
    }

    [Test]
    public void Parameters_Of_A_Text_From_Dictionaries()
    {
        object[] dictionaries =
        [
            new Dictionary<string, object?> { ["p"] = 5 },
            new Dictionary<string, int> { ["@p"] = 5 },
            new System.Collections.Hashtable { ["P"] = 5 }
        ];

        foreach (var dictionary in dictionaries)
        {
            Assert.That(Check.Values(Check.Sqlite.From<User>().Where("1 = @p", dictionary).ToSql()), Is.EqualTo(new[] { 5 }));
        }
    }

    public class NoKey
    {
        public string? Name { get; set; }
    }
}
