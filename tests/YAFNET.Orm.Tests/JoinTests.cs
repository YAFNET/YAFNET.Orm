// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

namespace YAF.Orm.Tests;

/// <summary>
/// RIGHT, FULL and CROSS JOIN. The user 3 has no topic, the topic 3 has no user, and the forum 3 is empty.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class JoinTests(TestDriver driver) : DatabaseTest(driver)
{
    [SetUp]
    public void AddRows()
    {
        this.Db.InsertAll([NewUser("User1"), NewUser("User2"), NewUser("User3")]);
        this.AddTopics();
    }

    [Test]
    public async Task A_Right_Join_Keeps_The_Rows_Of_The_Joined_Table()
    {
        int? nothing = null;
        var query = this.Db.From<Topic>().RightJoin<Forum>((t, f) => f.ID == t.ForumID);

        var rows = await Same(this.Db.SelectMulti<Topic, Forum>(query), this.Db.SelectMultiAsync<Topic, Forum>(query));

        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(x => (x.Item1.ID, x.Item2.ID)), Is.EquivalentTo(new[] { (1, 1), (2, 1), (3, 2), (0, 3) }));

            // the main table has no row here, the entity has the default values
            var empty = rows.Single(x => x.Item2.ID == 3).Item1;
            Assert.That(empty, Is.EqualTo(new Topic()).UsingPropertiesComparer());

            Assert.That(this.Db.RowCount(query), Is.EqualTo(4));
            Assert.That(this.Db.Select<Topic>(query).Select(x => x.ID), Is.EquivalentTo(new[] { 1, 2, 3, 0 }));
            Assert.That(this.Db.Select<Forum>(query).Select(x => x.Name), Is.EquivalentTo(new[] { "first", "first", "second", "empty" }));
            Assert.That(this.Db.Column<string>(query.Clone().Where(t => t.ID == nothing).Select<Forum>(f => f.Name)), Is.EqualTo(new[] { "empty" }));
        });
    }

    /// <summary>
    /// The joins are done from left to right, so the topic without a user is lost before the RIGHT JOIN.
    /// </summary>
    [Test]
    public void A_Right_Join_With_Another_Table()
    {
        var query = this.Db.From<User>()
            .Join<Topic>((u, t) => t.UserID == u.ID)
            .RightJoin<Topic, Forum>((t, f) => f.ID == t.ForumID);

        Assert.That(
            this.Db.SelectMulti<User, Topic, Forum>(query).Select(x => (x.Item1.ID, x.Item2.ID, x.Item3.ID)),
            Is.EquivalentTo(new[] { (1, 1, 1), (2, 2, 1), (0, 0, 2), (0, 0, 3) }));
    }

    [Test]
    public async Task A_Full_Join_Keeps_The_Rows_Of_Both_Tables()
    {
        if (this.Database.Dialect.Kind == DatabaseKind.MySql)
        {
            Assert.That(
                () => this.Db.From<Topic>().FullJoin<User>((t, u) => u.ID == t.UserID),
                Throws.TypeOf<NotSupportedException>().With.Message.EqualTo("MySQL has no FULL JOIN."));
            return;
        }

        var query = this.Db.From<Topic>().FullJoin<User>((t, u) => u.ID == t.UserID);
        var rows = await Same(this.Db.SelectMulti<Topic, User>(query), this.Db.SelectMultiAsync<Topic, User>(query));

        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(x => (x.Item1.ID, x.Item2.ID)), Is.EquivalentTo(new[] { (1, 1), (2, 2), (3, 0), (0, 3) }));
            Assert.That(rows.Single(x => x.Item2.ID == 0).Item2.Name, Is.Null.Or.Empty);
        });

        var three = this.Db.From<Topic>()
            .Join<Forum>((t, f) => f.ID == t.ForumID)
            .FullJoin<Topic, User>((t, u) => u.ID == t.UserID);

        Assert.That(
            this.Db.SelectMulti<Topic, Forum, User>(three).Select(x => (x.Item1.ID, x.Item2.ID, x.Item3.ID)),
            Is.EquivalentTo(new[] { (1, 1, 1), (2, 1, 2), (3, 2, 0), (0, 0, 3) }));
    }

    /// <summary>
    /// A required column is NULL if the join finds no row. In a joined text it is an empty text like every other NULL.
    /// </summary>
    [Test]
    public void A_Joined_Text_Of_A_Row_That_Is_Missing()
    {
        var left = this.Db.From<Topic>().LeftJoin<User>((t, u) => u.ID == t.UserID).OrderBy(t => t.ID);
        var right = this.Db.From<User>().RightJoin<Topic>((u, t) => u.ID == t.UserID).OrderBy<Topic>(t => t.ID);

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Column<string>(left.Clone().Select<User>(u => u.Name + "!")), Is.EqualTo(new[] { "User1!", "User2!", "!" }));
            Assert.That(this.Db.Column<string>(right.Clone().Select(u => "<" + u.Name + ">")), Is.EqualTo(new[] { "<User1>", "<User2>", "<>" }));
            Assert.That(this.Db.Column<int>(left.Clone().Where<User>(u => u.Name + "!" == "!").Select(t => t.ID)), Is.EqualTo(new[] { 3 }));
        });
    }

    [Test]
    public void A_Cross_Join_Has_All_Pairs()
    {
        var query = this.Db.From<Forum>().CrossJoin<User>();
        var pairs = this.Db.From<Forum>().CrossJoin<Forum>("other").Where<Forum, Forum>((a, b) => a.ID < b.ID);

        Assert.Multiple(() =>
        {
            Assert.That(
                this.Db.SelectMulti<Forum, User>(query).Select(x => (x.Item1.ID, x.Item2.ID)),
                Is.EquivalentTo(from forum in Enumerable.Range(1, 3) from user in Enumerable.Range(1, 3) select (forum, user)));
            Assert.That(
                this.Db.SelectMulti<Forum, Forum>(pairs).Select(x => (x.Item1.ID, x.Item2.ID)),
                Is.EquivalentTo(new[] { (1, 2), (1, 3), (2, 3) }));
        });
    }

    /// <summary>
    /// A join without a condition must not take the condition of the next one.
    /// </summary>
    [Test]
    public void Other_Joins_After_A_Cross_Join()
    {
        List<(int, int, int)> expected =
        [
            .. from topic in new[] { (ID: 1, ForumID: 1), (ID: 2, ForumID: 1), (ID: 3, ForumID: 2) }
               from user in Enumerable.Range(1, 3)
               select (topic.ID, user, topic.ForumID)
        ];

        Assert.Multiple(() =>
        {
            Assert.That(Read(this.Db.From<Topic>().CrossJoin<User>().Join<Forum>((t, f) => f.ID == t.ForumID)), Is.EquivalentTo(expected));
            Assert.That(Read(this.Db.From<Topic>().CrossJoin<User>().LeftJoin<Forum>((t, f) => f.ID == t.ForumID)), Is.EquivalentTo(expected));
            Assert.That(
                Read(this.Db.From<Topic>().CrossJoin<User>().RightJoin<Forum>((t, f) => f.ID == t.ForumID)),
                Is.EquivalentTo(expected.Append((0, 0, 3))));
            Assert.That(Read(this.Db.From<Topic>().Join<Forum>((t, f) => f.ID == t.ForumID).CrossJoin<User>()), Is.EquivalentTo(expected));
        });

        IEnumerable<(int, int, int)> Read(Query query)
        {
            return this.Db.SelectMulti<Topic, User, Forum>(query).Select(x => (x.Item1.ID, x.Item2.ID, x.Item3.ID));
        }
    }
}
