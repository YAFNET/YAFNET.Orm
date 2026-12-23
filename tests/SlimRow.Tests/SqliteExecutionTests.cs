// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

namespace SlimRow.Tests;

/// <summary>
/// Runs the generated SQL on SQLite and looks at the rows.
/// </summary>
[TestFixture]
public class SqliteExecutionTests
{
    private static readonly DateTime Start = SampleData.Start;

    private readonly List<User> users = SampleData.CreateUsers();

    private SqliteDatabase database = null!;

    [SetUp]
    public void Create()
    {
        this.database = new SqliteDatabase();
        this.database.Insert([.. this.users]);
    }

    [TearDown]
    public void Close()
    {
        this.database.Dispose();
    }

    /// <summary>
    /// Without NULL a condition has to find the same rows as the lambda finds in the list.
    /// </summary>
    [Test]
    public void Conditions_Find_The_Same_Rows_As_The_Lambda()
    {
        Assert.Multiple(() =>
        {
            foreach (var condition in SampleData.CreateConditions())
            {
                var expected = this.users.Where(condition.Compile()).Select(user => user.ID).ToArray();
                Assert.That(this.database.FindUsers(condition), Is.EqualTo(expected), condition.ToString());
            }
        });
    }

    [Test]
    public void Null_Has_The_Meaning_Of_Sql()
    {
        this.database.Insert(NewUser("null", null), NewUser("b", 3));
        int? nothing = null;

        Assert.Multiple(() =>
        {
            Assert.That(this.database.FindUsers(x => x.Name == "null"), Is.EqualTo(new[] { 41 }));
            Assert.That(this.database.FindUsers(x => x.RankID == nothing), Is.EqualTo(new[] { 41 }));
            Assert.That(this.database.FindUsers(x => x.RankID != 3 && x.ID > 40), Is.Empty);
            Assert.That(this.database.FindUsers(x => (x.RankID ?? 0) != 3 && x.ID > 40), Is.EqualTo(new[] { 41 }));
            Assert.That(this.database.FindUsers(x => !new[] { nothing }.Contains(x.RankID) && x.ID > 40), Is.EqualTo(new[] { 42 }));
        });
    }

    [Test]
    public void Special_Characters_Are_Found()
    {
        string[] names = ["100%", "a_b", "[SOLVED]", "wow!", "it's", @"back\slash", "Ärger ÖÜ", "$1 @p0", "Straße"];

        foreach (var name in names)
        {
            this.database.Insert(NewUser(name + " x", 1));
        }

        Assert.Multiple(() =>
        {
            for (var i = 0; i < names.Length; i++)
            {
                var name = names[i];
                int[] expected = [41 + i];
                Assert.That(this.database.FindUsers(x => x.Name.Contains(name)), Is.EqualTo(expected), name);
                Assert.That(this.database.FindUsers(x => x.Name.StartsWith(name)), Is.EqualTo(expected), name);
                Assert.That(this.database.FindUsers(x => x.Name.ToLower().Contains(name.ToLower())), Is.EqualTo(expected), name);
                Assert.That(this.database.FindUsers(x => x.Name.ToUpper() == (name + " x").ToUpper()), Is.EqualTo(expected).Or.Empty, name);
                Assert.That(this.database.FindUsers(x => x.Name == name + " x"), Is.EqualTo(expected), name);
            }
        });
    }

    [Test]
    public void More_Integers_Than_Parameters()
    {
        var ids = Enumerable.Range(38, 5000).ToArray();

        Assert.That(this.database.FindUsers(x => Sql.In(x.ID, ids)), Is.EqualTo(new[] { 38, 39, 40 }));
    }

    [Test]
    public void Paging()
    {
        var query = Check.Sqlite.From<User>().OrderBy(x => x.ID).Select(x => x.ID);

        Assert.Multiple(() =>
        {
            Assert.That(this.database.ReadColumn(query.Clone().Limit(5, 2)), Is.EqualTo(new[] { 6, 7 }));
            Assert.That(this.database.ReadColumn(query.Clone().Skip(38)), Is.EqualTo(new[] { 39, 40 }));
            Assert.That(this.database.ReadColumn(query.Clone().Take(0)), Is.Empty);
            Assert.That(this.database.ReadColumn(query.Clone().Skip(5).Take(0)), Is.Empty);
            Assert.That(this.database.ReadScalar(query.Clone().Limit(38, 10).ToCountSql()), Is.EqualTo(2));
            Assert.That(this.database.ReadScalar(query.ToCountSql()), Is.EqualTo(40));
            Assert.That(this.database.ReadScalar(query.Clone().SelectDistinct(x => x.BoardID).ToCountSql()), Is.EqualTo(3));
            Assert.That(this.database.ReadScalar(query.Clone().GroupBy(x => x.BoardID).Select(x => Sql.Count("1")).ToCountSql()), Is.EqualTo(3));
            Assert.That(this.database.ReadScalar(query.Clone().Select(x => Sql.Max(x.ID)).ToCountSql()), Is.EqualTo(1));
        });
    }

    [Test]
    public void Groups()
    {
        var query = Check.Sqlite.From<User>()
            .GroupBy(x => new { Flag = x.Flags & 1, x.IsActive })
            .Having(x => Sql.Sum(x.ID) > 400)
            .Select(x => new { Flag = x.Flags & 1, Any = Sql.Max(x.IsActive), Count = Sql.Count("*") });

        Assert.That(this.database.Read(query.ToSql()).Single(), Is.EqualTo(new object[] { 0, 1, 20 }));
    }

    [Test]
    public void Union_All()
    {
        var first = Check.Sqlite.From<User>().Where(x => x.ID <= 2).Select(x => new { x.ID, x.Name });
        var second = Check.Sqlite.From<User>().OrderByDescending(x => x.ID).Take(2).Select(x => new { x.ID, x.Name });
        var union = first.Clone().UnionAll(second).OrderByDescending(x => x.ID);

        Assert.Multiple(() =>
        {
            Assert.That(this.database.ReadColumn(union), Is.EqualTo(new[] { 40, 39, 2, 1 }));
            Assert.That(this.database.ReadColumn(union.Clone().Limit(1, 2)), Is.EqualTo(new[] { 39, 2 }));
            Assert.That(this.database.ReadScalar(union.Clone().Take(3).ToCountSql()), Is.EqualTo(3));
        });
    }

    [Test]
    public void Subqueries_And_Joins()
    {
        this.database.Insert(new Forum { Name = "Root" }, new Forum { Name = "Child", ParentID = 1 });
        this.database.Insert(
            new Topic { ForumID = 1, UserID = 1, TopicName = "one" },
            new Topic { ForumID = 2, UserID = 2, TopicName = "two" },
            new Topic { ForumID = 2, UserID = 99, TopicName = "three" });
        this.database.Insert(
            new Message { TopicID = 1, UserID = 1 },
            new Message { TopicID = 1, UserID = 2 },
            new Message { TopicID = 2, UserID = 2 });

        var count = Check.Sqlite.From<Message>().Where<Message, Topic>((m, t) => m.TopicID == Sql.Outer(t.ID) && m.UserID < 5).Select(m => Sql.Count("1"));
        var query = Check.Sqlite.From<Topic>()
            .LeftJoin<User>((t, u) => u.ID == t.UserID)
            .Join<Forum>((t, f) => f.ID == t.ForumID)
            .LeftJoin<Forum, Forum>((f, p) => p.ID == f.ParentID, "parent")
            .OrderBy(t => t.ID)
            .Where(t => t.ID < 10)
            .Select<Topic, User, Forum, Forum>((t, u, f, p) => new { t.TopicName, u.Name, Forum = f.Name, Parent = p.Name, Messages = Sql.Query<int>(count) });

        object?[][] expected =
        [
            ["one", "User1", "Root", null, 2],
            ["two", "User2", "Child", "Root", 1],
            ["three", null, "Child", "Root", 0]
        ];

        Assert.Multiple(() =>
        {
            Assert.That(this.database.Read(query.ToSql()), Is.EqualTo(expected));
            Assert.That(this.database.Read(query.ToInlineSql()), Is.EqualTo(expected));
            Assert.That(
                this.database.FindUsers(u => Sql.In(u.ID, Check.Sqlite.From<Message>().Select(m => m.UserID))),
                Is.EqualTo(new[] { 1, 2 }));
        });

        this.database.Execute(this.database.Build.UpdateOnly(() => new Topic { Views = Sql.Query<int>(count) }));
        this.database.Execute(this.database.Build.UpdateAdd(() => new Topic { Views = 10 }, t => t.ID == 1));
        this.database.Execute(this.database.Build.Delete<Topic>(t => !Sql.In(t.UserID, Check.Sqlite.From<User>().Select(u => u.ID))));

        Assert.That(this.database.ReadColumn(Check.Sqlite.From<Topic>().OrderBy(t => t.ID).Select(t => t.Views)), Is.EqualTo(new[] { 12, 1 }));
    }

    [Test]
    public void Writing()
    {
        var user = NewUser("new", 1);
        user.Joined = new DateTime(2026, 12, 2, 5, 28, 40, DateTimeKind.Utc).AddTicks(9760356);
        user.ProviderKey = new Guid("01234567-89ab-cdef-0123-456789abcdef");

        var id = this.database.ReadScalar(this.database.Build.Insert(user, true));
        user.ID = 41;
        user.Name = "changed";
        this.database.Execute(this.database.Build.Update(user)!);
        this.database.Insert(new UserForum { UserID = 1, ForumID = 1 }, new UserForum { UserID = 1, ForumID = 2 });

        Assert.Multiple(() =>
        {
            Assert.That(id, Is.EqualTo(41));
            Assert.That(
                this.database.Read("SELECT \"Name\", \"Joined\", \"ProviderKey\", \"IsActive\", \"Level\", TYPEOF(\"ProviderKey\") FROM \"yaf_User\" WHERE \"UserID\" = 41")[0],
                Is.EqualTo(new object[] { "changed", "2026-12-02 05:28:40.9760356Z", user.ProviderKey.ToByteArray(), 0, "New", "blob" }));
            Assert.That(this.database.Execute(this.database.Build.Update(new UserForum { UserID = 1, ForumID = 2, AccessMaskID = 5 })!), Is.EqualTo(1));
            Assert.That(this.database.Execute(this.database.Build.DeleteEntity(new UserForum { UserID = 1, ForumID = 2 })), Is.EqualTo(1));
            Assert.That(this.database.Execute(this.database.Build.DeleteByIds<User>(new[] { 1, 2, 1000 })), Is.EqualTo(2));
            Assert.That(this.database.Execute(this.database.Build.DeleteAll<User>()), Is.EqualTo(39));
        });
    }

    [TestCase("fa-IR")]
    [TestCase("tr-TR")]
    public void Other_Cultures(string culture)
    {
        using var scope = new CultureScope(culture);
        var date = Start.AddHours(7).AddTicks(7);

        Assert.Multiple(() =>
        {
            Assert.That(this.database.FindUsers(x => x.Joined == date), Is.EqualTo(new[] { 7 }));
            Assert.That(this.database.FindUsers(x => x.Points == 1.25m), Is.EqualTo(new[] { 5 }));
            Assert.That(this.database.FindUsers(x => x.ID == -5 + 10), Is.EqualTo(new[] { 5 }));
            Assert.That(this.database.FindUsers(x => x.Name.ToUpper() == "Useri".Replace("i", "1").ToUpper()), Is.EqualTo(new[] { 1 }));
        });
    }

    [Test]
    public void Queries_Can_Be_Built_By_Many_Threads()
    {
        var expected = Build(0).Text;
        var statements = new SqlStatement[500];
        Parallel.For(0, statements.Length, i => statements[i] = Build(i));

        Assert.Multiple(() =>
        {
            Assert.That(statements.Select(statement => statement.Text).Distinct(), Is.EqualTo(new[] { expected }));
            Assert.That(statements.Select(statement => statement.Parameters[0].Value), Is.EqualTo(Enumerable.Range(0, statements.Length)));
        });

        static SqlStatement Build(int i)
        {
            return Check.MySql.From<Topic>().Join<User>((t, u) => t.UserID == u.ID).Where<Topic, User>((t, u) => t.ID == i && u.Name.Contains(i.ToString())).ToSql();
        }
    }

    private static User NewUser(string name, int? rank)
    {
        return new User { Name = name, RankID = rank, Joined = Start };
    }
}
