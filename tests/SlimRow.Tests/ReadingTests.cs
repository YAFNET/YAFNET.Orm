// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

using SlimRow.MySql;
using SlimRow.PostgreSQL;

namespace SlimRow.Tests;

/// <summary>
/// The reading methods, each one synchronous and asynchronous.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class ReadingTests(TestDriver driver) : DatabaseTest(driver)
{
    private static readonly int[] FirstIds = [1, 2, 3];

    private List<User> users = null!;

    [SetUp]
    public void AddRows()
    {
        this.users = this.AddUsers();
        this.AddTopics();
    }

    [Test]
    public async Task Select_Reads_Every_Property()
    {
        var rows = await Same(this.Db.Select<User>(), this.Db.SelectAsync<User>());

        Assert.That(rows, Is.EqualTo(this.users).UsingPropertiesComparer());
        Assert.That(rows[0].Joined.Kind, Is.EqualTo(DateTimeKind.Utc));
    }

    [Test]
    public async Task Select_With_Condition_Query_And_Text()
    {
        var query = this.Db.From<User>().Where(x => x.BoardID == 2).OrderByDescending(x => x.ID).Skip(1).Take(3);
        var expected = this.users.Where(x => x.BoardID == 2).OrderByDescending(x => x.ID).Skip(1).Take(3).ToList();

        var byCondition = await Same(this.Db.Select<User>(x => x.ID < 4), this.Db.SelectAsync<User>(x => x.ID < 4));
        var byQuery = await Same(this.Db.Select(query), this.Db.SelectAsync(query));
        var byText = await Same(
            this.Db.Select<User>(this.Quote("SELECT * FROM yaf_User WHERE UserID = @id OR Name = @name ORDER BY UserID"), new { id = 3, name = "User5" }),
            this.Db.SelectAsync<User>(
                this.Quote("SELECT * FROM yaf_User WHERE UserID = @id OR Name = @name ORDER BY UserID"),
                new Dictionary<string, object?> { ["id"] = 3, ["name"] = "User5" }));

        Assert.Multiple(() =>
        {
            Assert.That(byCondition.Select(x => x.ID), Is.EqualTo(FirstIds));
            Assert.That(byQuery, Is.EqualTo(expected).UsingPropertiesComparer());
            Assert.That(byText.Select(x => x.ID), Is.EqualTo(new[] { 3, 5 }));
        });
    }

    [Test]
    public async Task Select_Another_Class_By_Name()
    {
        var query = this.Db.From<Topic>().Join<User>((t, u) => u.ID == t.UserID).OrderBy(t => t.ID)
            .Select<Topic, User>((t, u) => new { t.ID, t.TopicName, USERNAME = u.Name, u.LastVisit, u.Email });

        var rows = await Same(this.Db.Select<TopicRow>(query), this.Db.SelectAsync<TopicRow>(query));

        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(x => x.ID), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(rows.Select(x => x.TopicName), Is.EqualTo(new[] { "a", "b" }));
            Assert.That(rows.Select(x => x.UserName), Is.EqualTo(new[] { "User1", "User2" }));
            Assert.That(rows[0].LastVisit, Is.EqualTo(Start.AddDays(1)));
            Assert.That(rows[0].Missing, Is.EqualTo(7));
        });
    }

    [Test]
    public void Select_The_Class_Of_A_Joined_Table()
    {
        var rows = this.Db.Select<User>(this.Db.From<Topic>().Join<User>((t, u) => u.ID == t.UserID).OrderBy(t => t.ID));

        Assert.That(rows, Is.EqualTo(this.users.Take(2)).UsingPropertiesComparer());
    }

    [Test]
    public async Task Select_Tuples_By_Position()
    {
        var query = this.Db.From<User>().Where(x => x.ID <= 2).OrderBy(x => x.ID).Select(x => new { x.Name, x.ID, x.Rights, x.Joined });

        var rows = await Same(
            this.Db.Select<(string Name, long Id, UserFlags Rights, DateTime Joined)>(query),
            this.Db.SelectAsync<(string Name, long Id, UserFlags Rights, DateTime Joined)>(query));

        Assert.Multiple(() =>
        {
            Assert.That(rows, Is.EqualTo(this.users.Take(2).Select(x => (x.Name, (long)x.ID, x.Rights, x.Joined))));
            Assert.That(
                this.Db.Select<(int, int, int, int, int, int, int, int, string)>("SELECT 1, 2, 3, 4, 5, 6, 7, 8, 'x'"),
                Is.EqualTo(new[] { (1, 2, 3, 4, 5, 6, 7, 8, "x") }));
            Assert.That(() => this.Db.Select<(int, int)>("SELECT 1, 2, 3"), Throws.InvalidOperationException.With.Message.Contains("3 columns"));
            Assert.That(this.Db.Select<int>(this.Db.From<User>().Where(x => x.ID < 4).Select(x => x.ID)), Is.EqualTo(FirstIds));
        });
    }

    [Test]
    public async Task Select_Dynamic()
    {
        var sql = this.Quote("SELECT UserID AS Id, Name, Points, NULL AS Missing FROM yaf_User WHERE UserID = @id");
        var row = this.Db.Select<dynamic>(sql, new { id = 5 }).Single();
        var asyncRow = (IDictionary<string, object?>)(await this.Db.SelectAsync<dynamic>(sql, new { id = 5 })).Single();

        Assert.Multiple(() =>
        {
            Assert.That((object)row.Id, Is.EqualTo(5));
            Assert.That((object)row.Name, Is.EqualTo("User5"));
            Assert.That(asyncRow.Keys, Is.EqualTo(new[] { "Id", "Name", "Points", "Missing" }));
            Assert.That(asyncRow["Points"], Is.EqualTo(1.25));
            Assert.That(asyncRow["Missing"], Is.Null);
        });
    }

    [Test]
    public async Task Where_Compares_Each_Property()
    {
        this.Db.Insert(NewUser("null"));

        var rows = await Same(
            this.Db.Where<User>(new { BoardID = 2, IsActive = true, Level = Level.Member }),
            this.Db.WhereAsync<User>(new { BoardID = 2, IsActive = true, Level = Level.Member }));

        Assert.Multiple(() =>
        {
            Assert.That(rows, Is.EqualTo(this.users.Where(x => x.BoardID == 2 && x.IsActive && x.Level == Level.Member)).UsingPropertiesComparer());
            Assert.That(rows, Is.Not.Empty);
            Assert.That(this.Db.Where<User>(new { RankID = (int?)null }).Select(x => x.Name), Is.EqualTo(new[] { "null" }));
            Assert.That(() => this.Db.Where<User>(new { Unknown = 1 }), Throws.ArgumentException.With.Message.Contains("Unknown"));
            Assert.That(() => this.Db.Where<User>(new { }), Throws.ArgumentException);
        });
    }

    [Test]
    public async Task SelectByIds()
    {
        var rows = await Same(this.Db.SelectByIds<User>(FirstIds), this.Db.SelectByIdsAsync<User>(FirstIds));
        this.Commands.Clear();

        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(x => x.ID), Is.EquivalentTo(FirstIds));
            Assert.That(this.Db.SelectByIds<User>(new List<int>()), Is.Empty);
            Assert.That(this.Commands, Is.Empty);
            Assert.That(this.Db.SelectByIds<User>(Enumerable.Range(1, 70000)), Has.Count.EqualTo(40));
            Assert.That(() => this.Db.SelectByIds<UserForum>(FirstIds), Throws.InvalidOperationException);
        });
    }

    [Test]
    public async Task SelectByIds_With_Many_Guids()
    {
        var roles = Enumerable.Range(1, 1500).Select(i => new Role { Id = new Guid(i, 0, 0, new byte[8]), Name = "r" + i }).ToList();
        this.Db.BulkInsert(roles);

        var rows = await this.Db.SelectByIdsAsync<Role>(roles.Select(x => x.Id));

        Assert.That(rows.Select(x => x.Name), Is.EquivalentTo(roles.Select(x => x.Name)));
    }

    /// <summary>
    /// The names of the columns of an entity are known, but not after a callback has changed the text.
    /// </summary>
    [Test]
    public void A_Callback_Can_Change_The_Columns()
    {
        this.AddTopics();
        var before = this.Db.Select<Forum>(x => x.ID == 2).Single();
        this.Db.BeforeExecute = command =>
        {
            command.CommandText = this.Quote("SELECT Name, 7 AS ParentID, ForumID FROM yaf_Forum WHERE ForumID = @p0");
        };

        var changed = this.Db.Select<Forum>(x => x.ID == 2).Single();

        this.Db.BeforeExecute = command =>
        {
            command.CommandText = this.Quote("SELECT ForumID FROM yaf_Forum WHERE ForumID = @p0");
        };

        var fewer = this.Db.Select<Forum>(x => x.ID == 2).Single();
        this.Db.BeforeExecute = null;
        var after = this.Db.Select<Forum>(x => x.ID == 2).Single();

        Assert.Multiple(() =>
        {
            Assert.That((before.ID, before.ParentID, before.Name), Is.EqualTo((2, (int?)1, "second")));
            Assert.That((changed.ID, changed.ParentID, changed.Name), Is.EqualTo((2, (int?)7, "second")));
            Assert.That((fewer.ID, fewer.ParentID), Is.EqualTo((2, (int?)null)));
            Assert.That(after, Is.EqualTo(before).UsingPropertiesComparer());
        });
    }

    [Test]
    public async Task Single_Is_The_First_Row_Or_Null()
    {
        var query = this.Db.From<User>().Where(x => x.ID > 5).OrderBy(x => x.ID).Skip(2);

        var byCondition = await Same(this.Db.Single<User>(x => x.Name == "User7"), this.Db.SingleAsync<User>(x => x.Name == "User7"));
        var queryText = query.ToInlineSql();
        var byQuery = await Same(this.Db.Single(query), this.Db.SingleAsync(query));
        var byText = await Same(
            this.Db.Single<TopicRow>(this.Quote("SELECT TopicID AS ID FROM yaf_Topic WHERE Views = @views"), new { views = 7 }),
            this.Db.SingleAsync<TopicRow>(this.Quote("SELECT TopicID AS ID FROM yaf_Topic WHERE Views = @views"), new { views = 7 }));
        var missing = await Same(this.Db.Single<User>(x => x.ID == 99), this.Db.SingleAsync<User>(x => x.ID == 99));

        Assert.Multiple(() =>
        {
            Assert.That(byCondition!.ID, Is.EqualTo(7));
            Assert.That(byQuery!.ID, Is.EqualTo(8));
            Assert.That(byText!.ID, Is.EqualTo(2));
            Assert.That(missing, Is.Null);
            Assert.That(this.Db.Single<User>(this.Quote("SELECT * FROM yaf_User WHERE 1 = 0")), Is.Null);
            Assert.That(this.Db.Single(this.Db.From<User>().Take(0)), Is.Null);
            Assert.That(query.ToInlineSql(), Is.EqualTo(queryText), "the query is not changed");
        });
    }

    [Test]
    public async Task SingleById()
    {
        var user = await Same(this.Db.SingleById<User>(4), this.Db.SingleByIdAsync<User>(4));
        var missing = await Same(this.Db.SingleById<User>(99), this.Db.SingleByIdAsync<User>(99));

        Assert.Multiple(() =>
        {
            Assert.That(user, Is.EqualTo(this.users[3]).UsingPropertiesComparer());
            Assert.That(missing, Is.Null);
            Assert.That(() => this.Db.SingleById<User>(null!), Throws.ArgumentNullException);
        });
    }

    [Test]
    public async Task SelectMulti_Reads_All_Columns_Of_The_Entities()
    {
        var query = this.Db.From<Topic>().LeftJoin<User>((t, u) => u.ID == t.UserID).Join<Forum>((t, f) => f.ID == t.ForumID).OrderBy(t => t.ID);

        var rows = await this.Db.SelectMultiAsync<Topic, User, Forum>(query);
        var pairs = this.Db.SelectMulti<Forum, Topic>(query);

        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(x => x.Item1.TopicName), Is.EqualTo(new[] { "a", "b", "c" }));
            Assert.That(rows[1].Item2, Is.EqualTo(this.users[1]).UsingPropertiesComparer());
            Assert.That(rows.Select(x => x.Item3.Name), Is.EqualTo(new[] { "first", "first", "second" }));
            Assert.That(rows[2].Item3.ParentID, Is.EqualTo(1));
            Assert.That(pairs.Select(x => (x.Item1.Name, x.Item2.ID)), Is.EqualTo(new[] { ("first", 1), ("first", 2), ("second", 3) }));

            // an entity without a match has the default values
            Assert.That(rows[2].Item2, Is.Not.Null);
            Assert.That(rows[2].Item2.ID, Is.Zero);
            Assert.That(rows[2].Item2.Joined, Is.EqualTo(default(DateTime)));
        });
    }

    [Test]
    public async Task SelectMulti_With_Projection_And_Paging()
    {
        var query = this.Db.From<Topic>().Join<User>((t, u) => u.ID == t.UserID).Join<Forum>((t, f) => f.ID == t.ForumID)
            .OrderByDescending(t => t.ID).Skip(1).Take(1)
            .Select<Topic, User, Forum>((topic, user, forum) => new { user, forum, topic });

        var rows = await this.Db.SelectMultiAsync<User, Forum, Topic>(query);

        Assert.Multiple(() =>
        {
            Assert.That(rows.Single().Item1.Name, Is.EqualTo("User1"));
            Assert.That(rows.Single().Item3.TopicName, Is.EqualTo("a"));
            Assert.That(this.Db.SelectMulti<User, Forum, Topic>(query).Single().Item2.Name, Is.EqualTo("first"));

            // the wrong order would give wrong values
            Assert.That(() => this.Db.SelectMulti<Topic, User, Forum>(query), Throws.InvalidOperationException.With.Message.Contains("Topic.TopicID"));
            Assert.That(() => this.Db.SelectMulti<User, Forum>(query), Throws.InvalidOperationException);
        });
    }

    [Test]
    public async Task SelectMulti_With_Up_To_Six_Entities()
    {
        this.Db.Insert(new Message { TopicID = 1, UserID = 2, Text = "m" });
        this.Db.Insert(new UserForum { UserID = 1, ForumID = 1, AccessMaskID = 4 });
        this.Db.Insert(new UserRole { UserID = 1, RoleID = 8 });
        var query = this.Db.From<Topic>()
            .Join<User>((t, u) => u.ID == t.UserID)
            .Join<Forum>((t, f) => f.ID == t.ForumID)
            .Join<Message>((t, m) => m.TopicID == t.ID)
            .Join<User, UserForum>((u, a) => a.UserID == u.ID)
            .Join<User, UserRole>((u, r) => r.UserID == u.ID);

        var four = await Same(this.Db.SelectMulti<Topic, User, Forum, Message>(query), this.Db.SelectMultiAsync<Topic, User, Forum, Message>(query));
        var five = await Same(
            this.Db.SelectMulti<Topic, User, Forum, Message, UserForum>(query),
            this.Db.SelectMultiAsync<Topic, User, Forum, Message, UserForum>(query));
        var six = await Same(
            this.Db.SelectMulti<Topic, User, Forum, Message, UserForum, UserRole>(query),
            this.Db.SelectMultiAsync<Topic, User, Forum, Message, UserForum, UserRole>(query));

        Assert.Multiple(() =>
        {
            Assert.That(four.Single().Item4.Text, Is.EqualTo("m"));
            Assert.That(five.Single().Item5.AccessMaskID, Is.EqualTo(4));
            Assert.That(six.Single().Item6.RoleID, Is.EqualTo(8));
            Assert.That(six.Single().Item1.TopicName, Is.EqualTo("a"));
        });
    }

    [Test]
    public void SelectMulti_With_The_Same_Class_Twice_And_With_A_Union()
    {
        var parents = this.Db.From<Forum>().Join<Forum>((child, parent) => parent.ID == child.ParentID, "parent");
        var first = this.Db.From<Topic>().Join<User>((t, u) => u.ID == t.UserID).Where(t => t.ID == 1);
        var second = this.Db.From<Topic>().Join<User>((t, u) => u.ID == t.UserID).Where(t => t.ID == 2);

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.SelectMulti<Forum, Forum>(parents).Select(x => (x.Item1.Name, x.Item2.Name)), Is.EqualTo(new[] { ("second", "first") }));
            Assert.That(
                this.Db.SelectMulti<Topic, User>(first.UnionAll(second)).Select(x => (x.Item1.ID, x.Item2.Name)),
                Is.EquivalentTo(new[] { (1, "User1"), (2, "User2") }));
        });
    }

    [Test]
    public async Task LoadSelect_Fills_The_References_With_One_Query()
    {
        var topics = await Same(this.Db.LoadSelect<Topic>(), this.Db.LoadSelectAsync<Topic>());
        this.Commands.Clear();
        var page = this.Db.LoadSelect<Topic>(this.Db.From<Topic>().OrderByDescending(x => x.ID).Take(1));
        var count = this.Commands.Count;
        var asyncPage = await this.Db.LoadSelectAsync<Topic>(this.Db.From<Topic>().OrderByDescending(x => x.ID).Take(1));

        Assert.Multiple(() =>
        {
            Assert.That(topics.Select(x => x.Forum!.Name), Is.EqualTo(new[] { "first", "first", "second" }));
            Assert.That(count, Is.EqualTo(2));
            Assert.That(page.Single().Forum!.ID, Is.EqualTo(2));
            Assert.That(asyncPage.Single().Forum!.ID, Is.EqualTo(2));
            Assert.That(this.Db.LoadSelect<Topic>(x => x.ID == 99), Is.Empty);
        });
    }

    [Test]
    public async Task LoadSingleById()
    {
        var topic = await Same(this.Db.LoadSingleById<Topic>(3), this.Db.LoadSingleByIdAsync<Topic>(3));
        var missing = await Same(this.Db.LoadSingleById<Topic>(99), this.Db.LoadSingleByIdAsync<Topic>(99));

        Assert.Multiple(() =>
        {
            Assert.That(topic!.Forum!.Name, Is.EqualTo("second"));
            Assert.That(missing, Is.Null);
        });
    }

    [Test]
    public void Load_Lists_And_Several_References_To_One_Table()
    {
        this.Db.Insert(new Duel { UserID = 1, OpponentID = 2 });
        this.Db.Insert(new Duel { UserID = 2 });

        var forums = this.Db.LoadSelect<ForumWithTopics>();
        var duels = this.Db.LoadSelect<Duel>();

        Assert.Multiple(() =>
        {
            Assert.That(forums.Select(x => string.Join(",", x.Topics.Select(topic => topic.TopicName))), Is.EqualTo(new[] { "a,b", "c", string.Empty }));
            Assert.That(duels.Select(x => x.User!.Name), Is.EqualTo(new[] { "User1", "User2" }));
            Assert.That(duels.Select(x => x.Opponent?.Name), Is.EqualTo(new[] { "User2", null }));
        });
    }

    [Test]
    public async Task Column_And_ColumnDistinct()
    {
        var query = this.Db.From<User>().OrderBy(x => x.ID).Skip(1).Take(5).Select(x => x.BoardID);
        var sql = this.Quote("SELECT RankID FROM yaf_User WHERE UserID <= @id ORDER BY UserID");
        this.Db.UpdateOnly(() => new User { RankID = null }, x => x.ID == 2);

        var values = await Same(this.Db.Column<int>(query), this.Db.ColumnAsync<int>(query));
        var texts = await Same(this.Db.Column<int?>(sql, new { id = 4 }), this.Db.ColumnAsync<int?>(sql, new { id = 4 }));
        var noNulls = await Same(this.Db.Column<int>(sql, new { id = 4 }), this.Db.ColumnAsync<int>(sql, new { id = 4 }));
        var distinct = await Same(this.Db.ColumnDistinct<int>(query), this.Db.ColumnDistinctAsync<int>(query));
        var distinctText = await Same(this.Db.ColumnDistinct<int>(sql, new { id = 40 }), this.Db.ColumnDistinctAsync<int>(sql, new { id = 40 }));

        Assert.Multiple(() =>
        {
            Assert.That(values, Is.EqualTo(new[] { 3, 1, 2, 3, 1 }));
            Assert.That(texts, Is.EqualTo(new int?[] { 1, null, 3, 0 }));
            Assert.That(noNulls, Is.EqualTo(new[] { 1, 0, 3, 0 }));
            Assert.That(distinct, Is.EquivalentTo(FirstIds));
            Assert.That(distinctText, Is.EquivalentTo(new[] { 0, 1, 2, 3 }));
            Assert.That(this.Db.Column<int>(this.Db.From<User>().Take(0).Select(x => x.ID)), Is.Empty);
        });
    }

    [Test]
    public async Task Dictionary_And_Lookup()
    {
        var names = this.Db.From<User>().OrderBy(x => x.ID).Take(2).Select(x => new { x.ID, x.Name });
        var namesSql = this.Quote("SELECT UserID, Name, Flags FROM yaf_User WHERE UserID <= @id");
        var boards = this.Db.From<User>().Where(x => x.ID <= 4).OrderBy(x => x.ID).Select(x => new { x.BoardID, x.ID });
        var boardsSql = this.Quote("SELECT BoardID, UserID FROM yaf_User WHERE UserID <= @id ORDER BY UserID");

        var byQuery = await Same(this.Db.Dictionary<int, string>(names), this.Db.DictionaryAsync<int, string>(names));
        var byText = await Same(this.Db.Dictionary<int, string>(namesSql, new { id = 2 }), this.Db.DictionaryAsync<int, string>(namesSql, new { id = 2 }));
        var lookups = new[]
        {
            this.Db.Lookup<int, int>(boards),
            await this.Db.LookupAsync<int, int>(boards),
            this.Db.Lookup<int, int>(boardsSql, new { id = 4 }),
            await this.Db.LookupAsync<int, int>(boardsSql, new { id = 4 })
        };

        Assert.Multiple(() =>
        {
            Assert.That(byQuery, Is.EqualTo(new Dictionary<int, string> { [1] = "User1", [2] = "User2" }));
            Assert.That(byText, Is.EqualTo(byQuery));

            foreach (var lookup in lookups)
            {
                Assert.That(lookup.Select(x => x.Key), Is.EqualTo(new[] { 2, 3, 1 }));
                Assert.That(lookup[2], Is.EqualTo(new[] { 1, 4 }));
                Assert.That(lookup[99], Is.Empty);
            }

            Assert.That(() => this.Db.Dictionary<int, int>(boards), Throws.InvalidOperationException.With.Message.Contains("'2'"));
            Assert.That(() => this.Db.Dictionary<string, int>("SELECT NULL, 1"), Throws.InvalidOperationException);
            Assert.That(() => this.Db.Dictionary<int, int>("SELECT 1"), Throws.InvalidOperationException);
            Assert.That(this.Db.Lookup<int?, int>("SELECT NULL, 1")[null], Is.EqualTo(new[] { 1 }));
        });
    }

    [Test]
    public async Task Scalar()
    {
        var query = this.Db.From<User>().OrderBy(x => x.ID).Skip(3).Select(x => x.Name);

        var byQuery = await Same(this.Db.Scalar<string>(query), this.Db.ScalarAsync<string>(query));
        var byText = await Same(
            this.Db.Scalar<int>(this.Quote("SELECT COUNT(*) FROM yaf_User WHERE UserID > @id"), new { id = 30 }),
            this.Db.ScalarAsync<int>(this.Quote("SELECT COUNT(*) FROM yaf_User WHERE UserID > @id"), new { id = 30 }));
        var highest = await Same(
            this.Db.Scalar<User, int>(x => Sql.Max(x.ID), x => x.BoardID == 1),
            this.Db.ScalarAsync<User, int>(x => Sql.Max(x.ID), x => x.BoardID == 1));
        var nothing = await Same(
            this.Db.Scalar<User, int>(x => Sql.Max(x.ID), x => x.ID > 99),
            this.Db.ScalarAsync<User, int>(x => Sql.Max(x.ID), x => x.ID > 99));

        Assert.Multiple(() =>
        {
            Assert.That(byQuery, Is.EqualTo("User4"));
            Assert.That(byText, Is.EqualTo(10));
            Assert.That(highest, Is.EqualTo(39));
            Assert.That(nothing, Is.Zero);
            Assert.That(this.Db.Scalar<User, int?>(x => Sql.Max(x.RankID), x => x.ID > 99), Is.Null);
            Assert.That(this.Db.Scalar<User, DateTime>(x => Sql.Max(x.Joined)), Is.EqualTo(this.users[39].Joined));
            Assert.That(this.Db.Scalar<int>("SELECT 1 WHERE 1 = 0"), Is.Zero);
            Assert.That(this.Db.Scalar<string>("SELECT NULL"), Is.Null);
            Assert.That(this.Db.Scalar<object>("SELECT 5"), Is.EqualTo(5));
        });
    }

    [Test]
    public async Task Scalar_Of_A_Statement_Without_A_Result()
    {
        var name = this.Db.Dialect.QuoteName(this.Db.Database);
        var alterDatabase = this.Db.Dialect.Kind switch
        {
            DatabaseKind.SqlServer => "ALTER DATABASE CURRENT SET AUTO_CLOSE OFF",
            DatabaseKind.MySql => $"ALTER DATABASE {name} CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci",
            DatabaseKind.PostgreSql => $"ALTER DATABASE {name} SET lock_timeout = 0",
            _ => "VACUUM"
        };
        var update = this.Quote("UPDATE yaf_User SET Flags = Flags + 100 WHERE UserID = @id");
        var id = new { id = 1 };

        Assert.That(this.Db.Scalar<int>(alterDatabase), Is.Zero);
        Assert.That(await this.Db.ScalarAsync<int>(alterDatabase), Is.Zero);
        Assert.That(this.Db.Scalar<int?>(update, id), Is.Null);
        Assert.That(await this.Db.ScalarAsync<int?>(update, id), Is.Null);
        Assert.That(this.Db.Scalar<string>(update, id), Is.Null);
        Assert.That(await this.Db.ScalarAsync<object>(update, id), Is.Null);
        Assert.That(this.Db.Scalar<Guid>(this.Quote("CREATE INDEX idx_scalar ON yaf_Topic (Views)")), Is.EqualTo(Guid.Empty));
        Assert.That(this.Db.SingleById<User>(1)!.Flags, Is.EqualTo(this.users[0].Flags + 400), "each statement ran once");

        var none = this.Quote("DELETE FROM yaf_User WHERE 1 = 0");

        Assert.Multiple(() =>
        {
            foreach (var read in new Action[]
            {
                () => this.Db.Select<int>(none),
                () => this.Db.Select<User>(none),
                () => this.Db.Single<int>(none),
                () => this.Db.Column<int>(none),
                () => this.Db.ColumnDistinct<int>(none),
                () => this.Db.Dictionary<int, int>(none),
                () => this.Db.Lookup<int, int>(none)
            })
            {
                Assert.That(() => read(), Throws.InvalidOperationException.With.Message.Contains("Execute"));
            }

            Assert.That(async () => await this.Db.ColumnAsync<int>(none), Throws.InvalidOperationException.With.Message.Contains("Execute"));
            Assert.That(() => this.Db.Scalar<int>("wrong"), Throws.InstanceOf<System.Data.Common.DbException>());
            Assert.That(this.Db.Count<User>(), Is.EqualTo(40));
        });
    }

    [Test]
    public async Task Count_Exists_And_RowCount()
    {
        var page = this.Db.From<User>().OrderBy(x => x.ID).Skip(38).Take(10);
        var groups = this.Db.From<User>().GroupBy(x => x.BoardID).Select(x => new { x.BoardID });
        var distinct = this.Db.From<User>().SelectDistinct(x => x.Flags);

        var all = await Same(this.Db.Count<User>(), this.Db.CountAsync<User>());
        var some = await Same(this.Db.Count<User>(x => x.ID > 38), this.Db.CountAsync<User>(x => x.ID > 38));
        var rows = await Same(this.Db.RowCount(page), this.Db.RowCountAsync(page));
        var exists = await Same(this.Db.Exists<User>(x => x.ID == 5), this.Db.ExistsAsync<User>(x => x.ID == 5));
        var missing = await Same(this.Db.Exists<User>(x => x.ID == 99), this.Db.ExistsAsync<User>(x => x.ID == 99));
        var pageExists = await Same(this.Db.Exists(page), this.Db.ExistsAsync(page));

        Assert.Multiple(() =>
        {
            Assert.That(all, Is.EqualTo(40));
            Assert.That(some, Is.EqualTo(2));
            Assert.That(rows, Is.EqualTo(2));
            Assert.That(this.Db.RowCount(groups), Is.EqualTo(3));
            Assert.That(this.Db.RowCount(distinct), Is.EqualTo(16));
            Assert.That((exists, missing, pageExists), Is.EqualTo((true, false, true)));
            Assert.That(this.Db.Exists(this.Db.From<User>().Skip(40)), Is.False);
            Assert.That(this.Db.Exists(this.Db.From<User>().Take(0)), Is.False);
            Assert.That(this.Db.Exists<Message>(), Is.False);
            Assert.That(this.Db.Exists(groups.Clone().Having(x => Sql.Count(x.ID) > 99)), Is.False);
            Assert.That(this.Db.Exists(this.Db.From<User>().Where(x => x.ID == 99).UnionAll(this.Db.From<User>().Where(x => x.ID == 1))), Is.True);
        });
    }

    /// <summary>
    /// Section 10.5: every method keeps the paging.
    /// </summary>
    [Test]
    public async Task Every_Method_Keeps_The_Paging()
    {
        var page = this.Db.From<User>().OrderBy(x => x.ID).Skip(2).Take(2);
        var pairs = page.Clone().Select(x => new { x.ID, x.Name });
        int[] expected = [3, 4];

        Assert.That(this.Db.Select(page).Select(x => x.ID), Is.EqualTo(expected));
        Assert.That((await this.Db.SelectAsync(page)).Select(x => x.ID), Is.EqualTo(expected));
        Assert.That(this.Db.Select<(int Id, string)>(pairs).Select(x => x.Id), Is.EqualTo(expected));
        Assert.That(this.Db.Select<dynamic>(pairs).Select(x => (int)x.ID), Is.EqualTo(expected));
        Assert.That(this.Db.Single(page)!.ID, Is.EqualTo(3));
        Assert.That((await this.Db.SingleAsync(page))!.ID, Is.EqualTo(3));
        Assert.That(this.Db.Column<int>(pairs), Is.EqualTo(expected));
        Assert.That(await this.Db.ColumnAsync<int>(pairs), Is.EqualTo(expected));
        Assert.That(this.Db.ColumnDistinct<int>(pairs), Is.EquivalentTo(expected));
        Assert.That(await this.Db.ColumnDistinctAsync<int>(pairs), Is.EquivalentTo(expected));
        Assert.That(this.Db.Dictionary<int, string>(pairs).Keys, Is.EquivalentTo(expected));
        Assert.That((await this.Db.DictionaryAsync<int, string>(pairs)).Keys, Is.EquivalentTo(expected));
        Assert.That(this.Db.Lookup<int, string>(pairs).Select(x => x.Key), Is.EqualTo(expected));
        Assert.That((await this.Db.LookupAsync<int, string>(pairs)).Select(x => x.Key), Is.EqualTo(expected));
        Assert.That(this.Db.Scalar<int>(pairs), Is.EqualTo(3));
        Assert.That(await this.Db.ScalarAsync<int>(pairs), Is.EqualTo(3));
        Assert.That(this.Db.RowCount(page), Is.EqualTo(2));
        Assert.That(await this.Db.RowCountAsync(page), Is.EqualTo(2));
        Assert.That(this.Db.LoadSelect<User>(page).Select(x => x.ID), Is.EqualTo(expected));
        Assert.That((await this.Db.LoadSelectAsync<User>(page)).Select(x => x.ID), Is.EqualTo(expected));

        var joined = this.Db.From<Topic>().Join<Forum>((t, f) => f.ID == t.ForumID).OrderBy(t => t.ID).Skip(1).Take(1);
        Assert.That(this.Db.SelectMulti<Topic, Forum>(joined).Select(x => x.Item1.ID), Is.EqualTo(new[] { 2 }));
        Assert.That((await this.Db.SelectMultiAsync<Topic, Forum>(joined)).Select(x => x.Item1.ID), Is.EqualTo(new[] { 2 }));
    }

    [Test]
    public void A_Query_Of_Another_Database_Is_Rejected()
    {
        Dialect other = this.Db.Dialect.Kind == DatabaseKind.MySql ? new PostgreSqlDialect() : new MySqlDialect();

        Assert.That(() => this.Db.Select(other.From<User>()), Throws.ArgumentException.With.Message.Contains(other.ServerName));
    }

    public class TopicRow
    {
        public int ID { get; set; }

        public string? TopicName { get; set; }

        public string? UserName { get; set; }

        public DateTime? LastVisit { get; set; }

        public int Missing { get; set; } = 7;

        /// <summary>
        /// No column of the result belongs to it, so its type does not matter.
        /// </summary>
        public Version? Version { get; set; }
    }
}
