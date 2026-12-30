// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;
using NUnit.Framework.Constraints;

namespace YAF.Orm.Tests;

/// <summary>
/// The SQL of INSERT, UPDATE and DELETE.
/// </summary>
[TestFixture]
public class StatementTests
{
    private const string InsertForum = "INSERT INTO [dbo].[yaf_Forum] ([ParentID], [Name]) VALUES (@p0, @p1)";

    private const string HasNewerTopics =
        "(SELECT COUNT(1) FROM [dbo].[yaf_Topic] WHERE [yaf_Topic].[ForumID] = [t].[ForumID] AND [yaf_Topic].[TopicID] > [t].[TopicID]) >= @p0";

    [Test]
    public void Insert()
    {
        var forum = new Forum { ID = 99, Name = "a" };

        Check.Sql(d => new StatementBuilder(d).Insert(forum).Text, InsertForum);
        Check.Sql(
            d => new StatementBuilder(d).Insert(forum, true).Text,
            string.Empty,
            sqlServer: InsertForum + "; SELECT CAST(SCOPE_IDENTITY() AS BIGINT)",
            mySql: InsertForum + "; SELECT LAST_INSERT_ID()",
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
            InsertForum + ", (@p2, @p3)");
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
            "UPDATE [dbo].[yaf_Forum] SET [ParentID] = @p0, [Name] = @p1 WHERE [ForumID] = @p2");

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
            "UPDATE [dbo].[yaf_Forum] SET [ParentID] = @p0, [Name] = @p1 WHERE [yaf_Forum].[Name] = @p2");
    }

    [Test]
    public void Update_Only()
    {
        int? nothing = null;

        Check.Sql(
            d => new StatementBuilder(d).UpdateOnly(() => new User { Flags = 0, RankID = nothing, IsActive = false, Level = Level.Member }, x => x.ID == 5).Text,
            "UPDATE [dbo].[yaf_User] SET [Flags] = @p0, [RankID] = @p1, [IsActive] = @p2, [Level] = @p3 WHERE [yaf_User].[UserID] = @p4");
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

    [Test]
    public void Delete_By_Query()
    {
        var type = 1;
        int? nothing = null;
        var ids = new List<int> { 5, 6 };

        Check.Sql(
            d => new StatementBuilder(d).DeleteByQuery(d.From<Topic>().Where(x => x.Flags == type).And(x => x.ForumID == 5)).Text,
            "DELETE FROM [dbo].[yaf_Topic] WHERE [yaf_Topic].[Flags] = @p0 AND [yaf_Topic].[ForumID] = @p1");
        Check.Sql(
            d => new StatementBuilder(d).DeleteByQuery(d.From<Topic>().Where(x => x.PollID == nothing).Or(x => ids.Contains(x.ID)).And("Views > @views", new { views = 3 })).Text,
            "DELETE FROM [dbo].[yaf_Topic] WHERE ([yaf_Topic].[PollID] IS NULL OR [yaf_Topic].[TopicID] IN (@p0, @p1)) AND (Views > @p2)");
        Check.Sql(
            d => new StatementBuilder(d).DeleteByQuery(d.From<Topic>().Where(x => Sql.In(x.UserID, d.From<User>().Where(u => u.Name == "a").Select(u => u.ID))).And(x => x.Views < 2)).Text,
            "DELETE FROM [dbo].[yaf_Topic] WHERE [yaf_Topic].[UserID] IN (SELECT [yaf_User].[UserID] FROM [dbo].[yaf_User] WHERE [yaf_User].[Name] = @p0) AND [yaf_Topic].[Views] < @p1");
        Check.Sql(
            d => new StatementBuilder(d).DeleteByQuery(d.From<Topic>().Tag("why\nnow").Where(x => new List<int>().Contains(x.ID))).Text,
            "-- why\n-- now\nDELETE FROM [dbo].[yaf_Topic] WHERE 1 = 0");
    }

    [Test]
    public void Delete_By_Query_With_An_Alias()
    {
        Check.Sql(
            d =>
            {
                var newer = d.From<Topic>().Where<Topic, Topic>((x, o) => x.ForumID == Sql.Outer(Sql.Alias(o.ForumID, "t")) && x.ID > Sql.Outer(Sql.Alias(o.ID, "t"))).Select(x => Sql.Count("1"));

                return new StatementBuilder(d).DeleteByQuery(d.From<Topic>("t").Where(x => Sql.Query<int>(newer) >= 10)).Text;
            },
            "DELETE FROM [dbo].[yaf_Topic] AS [t] WHERE " + HasNewerTopics,
            sqlServer: "DELETE [t] FROM [dbo].[yaf_Topic] AS [t] WHERE " + HasNewerTopics,
            mySql: "DELETE [t] FROM [dbo].[yaf_Topic] AS [t] WHERE " + HasNewerTopics);
    }

    [Test]
    public void Delete_By_Query_Takes_Only_Conditions()
    {
        Assert.Multiple(() =>
        {
            foreach (var dialect in Check.All)
            {
                Rejects(query => query.Join<User>((t, u) => u.ID == t.UserID), "a join");
                Rejects(query => query.RawJoin("INNER JOIN x ON 1 = 1"), "a join");
                Rejects(query => query.UnionAll(dialect.From<Topic>()), "a UNION ALL");
                Rejects(query => query.Union(dialect.From<Topic>()), "has a UNION.");
                Rejects(query => query.GroupBy(x => x.UserID), "a GROUP BY");
                Rejects(query => query.Having(x => x.UserID == 1), "a HAVING");
                Rejects(query => query.SelectDistinct(x => x.UserID), "a DISTINCT");
                Rejects(query => query.Select(x => x.UserID), "selected columns");
                Rejects(query => query.Select("1"), "selected columns");
                Rejects(query => query.OrderBy(x => x.UserID), "an ORDER BY");
                Rejects(query => query.Take(5), "a limit");
                Rejects(query => query.Skip(5), "a limit");

                Assert.That(
                    () => new StatementBuilder(dialect).DeleteByQuery(dialect.From<Topic>()),
                    Throws.TypeOf<NotSupportedException>().With.Message.Contains("DeleteAll"));

                void Rejects(Func<Query<Topic>, Query<Topic>> change, string part)
                {
                    Assert.That(
                        () => new StatementBuilder(dialect).DeleteByQuery(change(dialect.From<Topic>().Where(x => x.ID == 1))),
                        Throws.TypeOf<NotSupportedException>().With.Message.Contains(part));
                }
            }

            Assert.That(() => new StatementBuilder(Check.Sqlite).DeleteByQuery(Check.MySql.From<Topic>().Where(x => x.ID == 1)), Throws.ArgumentException);
            Assert.That(() => new StatementBuilder(Check.Sqlite).DeleteByQuery<Topic>(null!), Throws.ArgumentNullException);
        });
    }

    [TestCaseSource(typeof(Check), nameof(Check.Dialects))]
    public void Delete_By_Query_With_More_Values_Than_Parameters(Dialect dialect)
    {
        var ids = Enumerable.Range(1, Check.PreferredParameters(dialect) + 1).ToList();
        var statement = new StatementBuilder(dialect).DeleteByQuery(dialect.From<Topic>().Where(x => ids.Contains(x.ID) && x.Views == 7));

        Assert.That(Check.Values(statement), Is.EqualTo(new object[] { 7 }));
    }

    [Test]
    public void A_Query_Is_Not_Changed_By_A_Delete()
    {
        var query = Check.Sqlite.From<Topic>("t").Where(x => x.ID == 1);
        var text = query.ToSql().Text;
        new StatementBuilder(Check.Sqlite).DeleteByQuery(query);

        Assert.That(query.ToSql().Text, Is.EqualTo(text));
    }

    [Test]
    public void A_Query_Is_No_Entity()
    {
        var builder = new StatementBuilder(Check.Sqlite);
        var query = Check.Sqlite.From<Topic>().Where(x => x.ID == 1);

        Assert.Multiple(() =>
        {
            Assert.That(() => builder.Insert(query), ThrowsQuery());
            Assert.That(() => builder.Update(query), ThrowsQuery());
            Assert.That(() => builder.Update(query, null), ThrowsQuery());
            Assert.That(() => builder.DeleteEntity(query), ThrowsQuery());
            Assert.That(() => builder.DeleteEntity<Query>(query), ThrowsQuery());
            Assert.That(() => builder.BulkInsert([query]), ThrowsQuery());
        });

        static IResolveConstraint ThrowsQuery()
        {
            return Throws.ArgumentException.With.Message.Contains("is a query and no entity");
        }
    }

    /// <summary>
    /// A call with a query prefers these overloads, and they are an error for the compiler. So the test can only look at their attributes.
    /// </summary>
    [TestCase("Insert")]
    [TestCase("InsertAsync")]
    [TestCase("Update")]
    [TestCase("UpdateAsync")]
    [TestCase("Upsert")]
    [TestCase("UpsertAsync")]
    public void A_Call_With_A_Query_Does_Not_Compile(string name)
    {
        var overload = typeof(ConnectionExtensions).GetMethods().Single(method => method.Name == name && !method.IsGenericMethod);
        var priority = overload.CustomAttributes.Single(attribute => attribute.AttributeType.Name == "OverloadResolutionPriorityAttribute");

        Assert.Multiple(() =>
        {
            Assert.That(overload.GetParameters()[1].ParameterType, Is.EqualTo(typeof(Query)));
            Assert.That(overload.GetCustomAttributes(typeof(ObsoleteAttribute), false).Cast<ObsoleteAttribute>().Single().IsError, Is.True);
            Assert.That(priority.ConstructorArguments.Single().Value, Is.EqualTo(1));
        });
    }

    /// <summary>
    /// The compiler takes the number from the attribute, .NET Framework has only the one of the library.
    /// </summary>
    [Test]
    public void The_Priority_Of_An_Overload_Can_Be_Read()
    {
        var overload = typeof(ConnectionExtensions).GetMethods().Single(method => method.Name == "Insert" && !method.IsGenericMethod);
        var priority = overload.GetCustomAttributes(false).Single(attribute => attribute.GetType().Name == "OverloadResolutionPriorityAttribute");

        Assert.That(priority.GetType().GetProperty("Priority")!.GetValue(priority), Is.EqualTo(1));
    }

    /// <summary>
    /// A call that is compiled anyway, for example with reflection, must not write anything.
    /// </summary>
    [TestCase("Insert")]
    [TestCase("InsertAsync")]
    [TestCase("Update")]
    [TestCase("UpdateAsync")]
    [TestCase("Upsert")]
    [TestCase("UpsertAsync")]
    public void A_Call_With_A_Query_Throws(string name)
    {
        var overload = typeof(ConnectionExtensions).GetMethods().Single(method => method.Name == name && !method.IsGenericMethod);
        var arguments = overload.GetParameters()
            .Select(parameter => parameter.ParameterType == typeof(Query) ? Check.Sqlite.From<Topic>()
                : parameter.ParameterType.IsValueType ? Activator.CreateInstance(parameter.ParameterType)
                : null)
            .ToArray();

        Assert.That(
            () => overload.Invoke(null, arguments),
            Throws.InnerException.TypeOf<ArgumentException>().And.InnerException.Message.Contains("A query is no entity"));
    }

    [Test]
    public void Bulk_Insert_Of_Rows_With_Only_A_Generated_Key()
    {
        foreach (var dialect in Check.All)
        {
            var builder = new StatementBuilder(dialect);

            Assert.That(
                builder.BulkInsert([new OnlyKey(), new OnlyKey()]).Select(statement => statement.Text),
                Is.EqualTo(Enumerable.Repeat(builder.Insert(new OnlyKey()).Text, 2)),
                dialect.ServerName);
        }
    }

    /// <summary>
    /// The default of a column is only for statements that do not name the column.
    /// </summary>
    [Test]
    public void Insert_Writes_Null_For_A_Column_With_A_Default()
    {
        Check.Sql(d => new StatementBuilder(d).Insert(new WithDefault()).Text, "INSERT INTO [dbo].[yaf_WithDefault] ([Number], [Text]) VALUES (@p0, @p1)");
        Assert.That(Check.Values(new StatementBuilder(Check.Sqlite).Insert(new WithDefault())), Is.EqualTo(new object?[] { null, null }));
    }

    public class OnlyKey
    {
        [Attributes.AutoIncrement]
        public int ID { get; set; }
    }
}
