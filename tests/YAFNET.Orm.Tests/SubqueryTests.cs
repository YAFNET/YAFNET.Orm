// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq;

using NUnit.Framework;

namespace YAF.Orm.Tests;

[TestFixture]
public class SubqueryTests
{
    [Test]
    public void Parameters_Are_Numbered_Together()
    {
        Check.Sql(
            d =>
            {
                var count = d.From<Message>().Where<Message, Topic>((m, t) => m.TopicID == Sql.Outer(t.ID) && m.UserID == 7).Select(m => Sql.Count("1"));

                return d.From<Topic>()
                    .Where(t => t.ForumID == 3)
                    .Select(t => new { Fixed = 1, Count = Sql.Query<int>(count), t.Views })
                    .ToSql().Text;
            },
            "SELECT @p0 AS [Fixed], (SELECT COUNT(1) FROM [dbo].[yaf_Message] WHERE [yaf_Message].[TopicID] = [yaf_Topic].[TopicID] AND [yaf_Message].[UserID] = @p1) AS [Count],"
            + " [yaf_Topic].[Views] FROM [dbo].[yaf_Topic] WHERE [yaf_Topic].[ForumID] = @p2");
    }

    [Test]
    public void Values_Have_The_Order_Of_The_Text()
    {
        var count = Check.Sqlite.From<Message>().Where(m => m.UserID == 7).Select(m => Sql.Count("1"));
        var statement = Check.Sqlite.From<Topic>().Where(t => t.ForumID == 3 && Sql.Query<int>(count) > 5).Select(t => 1).ToSql();

        Assert.That(Check.Values(statement), Is.EqualTo(new object[] { 1, 3, 7, 5 }));
    }

    [Test]
    public void In_With_A_Query()
    {
        Check.Sql(
            d => d.From<User>().Where(u => Sql.In(u.ID, d.From<Topic>().Where(t => t.Views > 5).Select(t => t.UserID))).Select("1").ToSql().Text,
            "SELECT 1 FROM [dbo].[yaf_User] WHERE [yaf_User].[UserID] IN (SELECT [yaf_Topic].[UserID] FROM [dbo].[yaf_Topic] WHERE [yaf_Topic].[Views] > @p0)");
        Check.Sql(
            d => d.From<User>().Where(u => !Sql.In(u.ID, d.From<Topic>().Select(t => t.UserID))).Select("1").ToSql().Text,
            "SELECT 1 FROM [dbo].[yaf_User] WHERE [yaf_User].[UserID] NOT IN (SELECT [yaf_Topic].[UserID] FROM [dbo].[yaf_Topic])");
    }

    /// <summary>
    /// SQL Server does not allow an order without a limit there, and it has no meaning.
    /// </summary>
    [Test]
    public void Order_Without_A_Limit_In_A_Subquery()
    {
        const string Subquery = "SELECT 1 FROM [dbo].[yaf_User] WHERE [yaf_User].[UserID] IN (SELECT [yaf_Topic].[UserID] FROM [dbo].[yaf_Topic]";

        Check.Sql(
            d => d.From<User>().Where(u => Sql.In(u.ID, d.From<Topic>().OrderBy(t => t.Views).Select(t => t.UserID))).Select("1").ToSql().Text,
            Subquery + " ORDER BY [yaf_Topic].[Views])",
            sqlServer: Subquery + ")");
    }

    [Test]
    public void Order_And_Limit_In_A_Subquery()
    {
        Check.Sql(
            d => d.From<User>().Where(u => Sql.In(u.ID, d.From<Topic>().OrderBy(t => t.Views).Take(3).Select(t => t.UserID))).Select("1").ToSql().Text,
            "SELECT 1 FROM [dbo].[yaf_User] WHERE [yaf_User].[UserID] IN (SELECT [yaf_Topic].[UserID] FROM [dbo].[yaf_Topic] ORDER BY [yaf_Topic].[Views] LIMIT @p0)",
            sqlServer: "SELECT 1 FROM [dbo].[yaf_User] WHERE [yaf_User].[UserID] IN (SELECT TOP (@p0) [yaf_Topic].[UserID] FROM [dbo].[yaf_Topic] ORDER BY [yaf_Topic].[Views])",
            mySql: "SELECT 1 FROM [dbo].[yaf_User] WHERE [yaf_User].[UserID] IN (SELECT * FROM (SELECT [yaf_Topic].[UserID] FROM [dbo].[yaf_Topic] ORDER BY [yaf_Topic].[Views] LIMIT @p0) AS [q])",
            sqlite: "SELECT 1 FROM [dbo].[yaf_User] WHERE [yaf_User].[UserID] IN (SELECT [yaf_Topic].[UserID] FROM [dbo].[yaf_Topic] ORDER BY [yaf_Topic].[Views] LIMIT 3)");

        Assert.That(
            Check.SqlServer.From<User>().Select(u => Sql.Query<int>(Check.SqlServer.From<Topic>().OrderBy(t => t.Views).Select(t => t.ID))).ToSql().Text,
            Does.Not.Contain("ORDER BY"));
    }

    [Test]
    public void Outer_Table_Can_Have_An_Alias_And_Be_Two_Levels_Away()
    {
        Check.Sql(
            d =>
            {
                var inner = d.From<Message>().Where<Message, Forum>((m, f) => m.ID == Sql.Outer(f).ID).Select(m => m.TopicID);
                var middle = d.From<Topic>().Where(t => Sql.In(t.ID, inner)).Select(t => Sql.Count("1"));

                return d.From<Forum>("f").Where(f => Sql.Query<int>(middle) > 1).Select(f => f.ID).ToSql().Text;
            },
            "SELECT [f].[ForumID] FROM [dbo].[yaf_Forum] AS [f] WHERE (SELECT COUNT(1) FROM [dbo].[yaf_Topic] WHERE [yaf_Topic].[TopicID] IN"
            + " (SELECT [yaf_Message].[TopicID] FROM [dbo].[yaf_Message] WHERE [yaf_Message].[MessageID] = [f].[ForumID])) > @p0");
    }

    [Test]
    public void Same_Table_Outside_And_Inside_Needs_An_Alias()
    {
        var hidden = Check.Sqlite.From<Forum>().Where<Forum, Forum>((f, o) => f.ParentID == Sql.Outer(o.ID)).Select(f => Sql.Count("1"));
        var visible = Check.Sqlite.From<Forum>("child").Where<Forum, Forum>((f, o) => f.ParentID == Sql.Outer(o.ID)).Select(f => Sql.Count("1"));

        Assert.Multiple(() =>
        {
            Assert.That(
                () => Check.Sqlite.From<Forum>().Select(f => Sql.Query<int>(hidden)).ToSql(),
                Throws.InvalidOperationException.With.Message.Contains("alias"));
            Assert.That(
                Check.Sqlite.From<Forum>().Select(f => Sql.Query<int>(visible)).ToSql().Text,
                Does.Contain("WHERE \"child\".\"ParentID\" = \"yaf_Forum\".\"ForumID\""));
        });
    }

    [Test]
    public void Wrong_Use_Is_An_Error()
    {
        var sqlite = Check.Sqlite;
        var correlated = sqlite.From<Message>().Where<Message, Topic>((m, t) => m.TopicID == Sql.Outer(t.ID));

        Assert.Multiple(() =>
        {
            Assert.That(() => correlated.ToSql(), Throws.InvalidOperationException.With.Message.Contains("Sql.Outer"));
            Assert.That(() => sqlite.From<Topic>().Select(t => Sql.Query<int>(correlated)).ToSql(), Throws.InvalidOperationException.With.Message.Contains("one column"));
            Assert.That(
                () => sqlite.From<Topic>().Select(t => Sql.Query<int>(Check.MySql.From<Forum>().Select(f => f.ID))),
                Throws.ArgumentException);
            Assert.That(
                () => sqlite.From<Topic>().Select(t => Sql.Query<int>(sqlite.From<Forum>().Where(f => f.ID == t.ForumID).Select(f => f.ID))),
                Throws.TypeOf<NotSupportedException>().With.Message.Contains("Sql.Outer"));
        });
    }

    [Test]
    public void Query_Is_Copied()
    {
        var inner = Check.Sqlite.From<Topic>().Select(t => Sql.Count("1"));
        var outer = Check.Sqlite.From<User>().Select(u => Sql.Query<int>(inner));
        var text = outer.ToSql().Text;
        inner.Where(t => t.ID == 1);

        Assert.That(outer.ToSql().Text, Is.EqualTo(text));
    }
}
