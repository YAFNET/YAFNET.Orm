// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

namespace SlimRow.Tests;

/// <summary>
/// The SQL of INSERT, UPDATE and DELETE.
/// </summary>
[TestFixture]
public class StatementTests
{
    private const string InsertForum = "INSERT INTO [dbo].[yaf_Forum] ([ParentID], [Name]) VALUES (@p0, @p1)";

    /// <summary>
    /// MySQL has no parameter for the NULL.
    /// </summary>
    private const string InsertForumWithNull = "INSERT INTO [dbo].[yaf_Forum] ([ParentID], [Name]) VALUES (NULL, @p0)";

    [Test]
    public void Insert()
    {
        var forum = new Forum { ID = 99, Name = "a" };

        Check.Sql(d => new StatementBuilder(d).Insert(forum).Text, InsertForum, mySql: InsertForumWithNull);
        Check.Sql(
            d => new StatementBuilder(d).Insert(forum, true).Text,
            string.Empty,
            sqlServer: InsertForum + "; SELECT CAST(SCOPE_IDENTITY() AS BIGINT)",
            mySql: InsertForumWithNull + "; SELECT LAST_INSERT_ID()",
            postgreSql: InsertForum + " RETURNING [ForumID]",
            sqlite: InsertForum + "; SELECT LAST_INSERT_ROWID()");

        var statement = new StatementBuilder(Check.SqlServer).Insert(forum);

        Assert.Multiple(() =>
        {
            Assert.That(Check.Values(statement), Is.EqualTo(new object?[] { null, "a" }));
            Assert.That(statement.Parameters[0].Type, Is.EqualTo(typeof(int)));
            Assert.That(
                new StatementBuilder(Check.SqlServer).Insert(new UserForum(), true).Text,
                Is.EqualTo("INSERT INTO [dbo].[yaf_UserForum] ([UserID], [ForumID], [AccessMaskID]) VALUES (@p0, @p1, @p2)"));
        });
    }

    [Test]
    public void Insert_Without_Columns()
    {
        Check.Sql(
            d => new StatementBuilder(d).Insert(new OnlyKey()).Text,
            "INSERT INTO [dbo].[yaf_OnlyKey] DEFAULT VALUES",
            mySql: "INSERT INTO [dbo].[yaf_OnlyKey] () VALUES ()");
    }

    [Test]
    public void Enum_Is_Stored_As_Number_Or_Text()
    {
        var statement = new StatementBuilder(Check.MySql).Insert(new User { Rights = UserFlags.Guest, Level = Level.Moderator });

        Assert.That(Check.Values(statement).AsEnumerable().Reverse().Take(2), Is.EqualTo(new object[] { "Moderator", 4 }));
    }

    [Test]
    public void Bulk_Insert()
    {
        Check.Sql(
            d => new StatementBuilder(d).BulkInsert([new Forum { Name = "a" }, new Forum { Name = "b" }]).Single().Text,
            InsertForum + ", (@p2, @p3)",
            mySql: InsertForumWithNull + ", (NULL, @p1)");
    }

    [TestCaseSource(typeof(Check), nameof(Check.Dialects))]
    public void Bulk_Insert_Is_Split_By_The_Limits(Dialect dialect)
    {
        var count = dialect.MaxParameters;
        var largest = Check.PreferredParameters(dialect);
        var statements = new StatementBuilder(dialect).BulkInsert(Enumerable.Range(0, count).Select(x => new Forum { Name = "a", ParentID = x })).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(statements.Sum(x => x.Parameters.Count), Is.EqualTo(2 * count));
            Assert.That(statements.Max(x => x.Parameters.Count), Is.LessThanOrEqualTo(largest));
            Assert.That(statements.Max(x => x.Parameters.Count), Is.GreaterThan(largest - 100));
            Assert.That(new StatementBuilder(dialect).BulkInsert(new List<Forum>()), Is.Empty);
        });
    }

    [Test]
    public void Parameter_Limits()
    {
        Assert.That(Check.All.Select(dialect => dialect.MaxParameters), Is.EqualTo(new[] { 2098, 65535, 65535, 32766 }));
    }

    [Test]
    public void Bulk_Insert_Has_At_Most_1000_Rows_On_Sql_Server()
    {
        var statements = new StatementBuilder(Check.SqlServer).BulkInsert(Enumerable.Range(0, 1001).Select(x => new QueryTests.NoKey())).ToList();

        Assert.That(statements.Select(x => x.Parameters.Count), Is.EqualTo(new[] { 500, 500, 1 }));
    }

    [Test]
    public void Update_And_Delete_Use_The_Whole_Key()
    {
        var entity = new UserForum { UserID = 1, ForumID = 2, AccessMaskID = 3 };

        Check.Sql(
            d => new StatementBuilder(d).Update(entity)!.Text,
            "UPDATE [dbo].[yaf_UserForum] SET [AccessMaskID] = @p0 WHERE [UserID] = @p1 AND [ForumID] = @p2");
        Check.Sql(
            d => new StatementBuilder(d).DeleteEntity(entity).Text,
            "DELETE FROM [dbo].[yaf_UserForum] WHERE [UserID] = @p0 AND [ForumID] = @p1");
        Check.Sql(
            d => new StatementBuilder(d).Update(new Forum { ID = 5, Name = "a" })!.Text,
            "UPDATE [dbo].[yaf_Forum] SET [ParentID] = @p0, [Name] = @p1 WHERE [ForumID] = @p2",
            mySql: "UPDATE [dbo].[yaf_Forum] SET [ParentID] = NULL, [Name] = @p0 WHERE [ForumID] = @p1");

        Assert.That(Check.Values(new StatementBuilder(Check.Sqlite).Update(entity)!), Is.EqualTo(new object[] { 3, 1, 2 }));
    }

    [Test]
    public void Nothing_To_Update()
    {
        Assert.Multiple(() =>
        {
            Assert.That(new StatementBuilder(Check.Sqlite).Update(new UserRole()), Is.Null);
            Assert.That(() => new StatementBuilder(Check.Sqlite).Update(new QueryTests.NoKey()), Throws.InvalidOperationException);
            Assert.That(() => new StatementBuilder(Check.Sqlite).DeleteEntity(new QueryTests.NoKey()), Throws.InvalidOperationException);
        });
    }

    [Test]
    public void Update_With_Condition()
    {
        Check.Sql(
            d => new StatementBuilder(d).Update(new Forum { Name = "a" }, x => x.Name == "b")!.Text,
            "UPDATE [dbo].[yaf_Forum] SET [ParentID] = @p0, [Name] = @p1 WHERE [yaf_Forum].[Name] = @p2",
            mySql: "UPDATE [dbo].[yaf_Forum] SET [ParentID] = NULL, [Name] = @p0 WHERE [yaf_Forum].[Name] = @p1");
    }

    [Test]
    public void Update_Only()
    {
        int? nothing = null;

        Check.Sql(
            d => new StatementBuilder(d).UpdateOnly(() => new User { Flags = 0, RankID = nothing, IsActive = false, Level = Level.Member }, x => x.ID == 5).Text,
            "UPDATE [dbo].[yaf_User] SET [Flags] = @p0, [RankID] = @p1, [IsActive] = @p2, [Level] = @p3 WHERE [yaf_User].[UserID] = @p4",
            mySql: "UPDATE [dbo].[yaf_User] SET [Flags] = @p0, [RankID] = NULL, [IsActive] = @p1, [Level] = @p2 WHERE [yaf_User].[UserID] = @p3");
        Check.Sql(
            d => new StatementBuilder(d).UpdateOnly<User>(() => new User { Name = "a" }, null).Text,
            "UPDATE [dbo].[yaf_User] SET [Name] = @p0");
        Check.Sql(
            d => new StatementBuilder(d).UpdateOnly(() => new Topic { Views = Sql.Query<int>(
                d.From<Message>().Where<Message, Topic>((m, t) => m.TopicID == Sql.Outer(t.ID)).Select(m => Sql.Count("1"))) }).Text,
            "UPDATE [dbo].[yaf_Topic] SET [Views] = (SELECT COUNT(1) FROM [dbo].[yaf_Message] WHERE [yaf_Message].[TopicID] = [yaf_Topic].[TopicID])");

        var statement = new StatementBuilder(Check.Sqlite).UpdateOnly(() => new User { Level = Level.Member, RankID = nothing, IsActive = true });

        Assert.Multiple(() =>
        {
            Assert.That(Check.Values(statement), Is.EqualTo(new object?[] { "Member", null, 1 }));
            Assert.That(() => new StatementBuilder(Check.Sqlite).UpdateOnly(() => new User()), Throws.TypeOf<NotSupportedException>());
            Assert.That(() => new StatementBuilder(Check.Sqlite).UpdateOnly(() => new User { Display = "a" }), Throws.TypeOf<NotSupportedException>().With.Message.Contains("Display"));
        });
    }

    [Test]
    public void Update_Add()
    {
        int? nothing = null;

        Check.Sql(
            d => new StatementBuilder(d).UpdateAdd(() => new Topic { Views = 1, Flags = -2 }, x => x.ID == 5).Text,
            "UPDATE [dbo].[yaf_Topic] SET [Views] = [Views] + @p0, [Flags] = [Flags] + @p1 WHERE [yaf_Topic].[TopicID] = @p2");

        Assert.Multiple(() =>
        {
            Assert.That(() => new StatementBuilder(Check.Sqlite).UpdateAdd(() => new Topic { TopicName = "a" }), Throws.TypeOf<NotSupportedException>());
            Assert.That(() => new StatementBuilder(Check.Sqlite).UpdateAdd(() => new Topic { PollID = nothing }), Throws.ArgumentException);
        });
    }

    [Test]
    public void Delete()
    {
        Check.Sql(
            d => new StatementBuilder(d).Delete<User>(x => x.ID == 5 || x.IsActive).Text,
            "DELETE FROM [dbo].[yaf_User] WHERE [yaf_User].[UserID] = @p0 OR [yaf_User].[IsActive] = 1",
            postgreSql: "DELETE FROM [dbo].[yaf_User] WHERE [yaf_User].[UserID] = @p0 OR [yaf_User].[IsActive]");
        Check.Sql(d => new StatementBuilder(d).Delete<User>(null).Text, "DELETE FROM [dbo].[yaf_User]");
        Check.Sql(d => new StatementBuilder(d).DeleteAll<User>().Text, "DELETE FROM [dbo].[yaf_User]");
        Check.Sql(d => new StatementBuilder(d).DeleteById<User>(5).Text, "DELETE FROM [dbo].[yaf_User] WHERE [UserID] = @p0");
        Check.Sql(d => new StatementBuilder(d).DeleteByIds<User>(new[] { 5, 6 }).Text, "DELETE FROM [dbo].[yaf_User] WHERE [UserID] IN (@p0, @p1)");
        Check.Sql(d => new StatementBuilder(d).DeleteByIds<User>(new List<int>()).Text, "DELETE FROM [dbo].[yaf_User] WHERE 1 = 0");

        Assert.Multiple(() =>
        {
            Assert.That(() => new StatementBuilder(Check.Sqlite).DeleteById<UserForum>(5), Throws.InvalidOperationException);
            Assert.That(() => new StatementBuilder(Check.Sqlite).DeleteByIds<User>(new int?[] { 1, null }), Throws.ArgumentException.With.Message.Contains("UserID"));
        });
    }

    public class OnlyKey
    {
        [Attributes.AutoIncrement]
        public int ID { get; set; }
    }
}
