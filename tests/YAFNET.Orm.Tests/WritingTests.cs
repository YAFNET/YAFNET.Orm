// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

using YAF.Orm.Attributes;

namespace YAF.Orm.Tests;

/// <summary>
/// The writing methods, each one synchronous and asynchronous.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class WritingTests(TestDriver driver) : DatabaseTest(driver)
{
    /// <summary>
    /// The number of the enum would be 0, and MySQL and MariaDB change each name to 0 for the comparison.
    /// </summary>
    [Test]
    public async Task DeleteById_With_An_Enum_As_Text()
    {
        this.Db.CreateTable<LevelText>();
        this.Db.InsertAll([new LevelText { Level = Level.New }, new LevelText { Level = Level.Member }, new LevelText { Level = Level.Moderator }]);

        Assert.That(this.Db.DeleteById<LevelText>(Level.New), Is.EqualTo(1));
        Assert.That(this.Db.Select<LevelText>().Select(x => x.Level), Is.EquivalentTo(new[] { Level.Member, Level.Moderator }));
        Assert.That(await this.Db.DeleteByIdAsync<LevelText>(Level.Member), Is.EqualTo(1));
        Assert.That(this.Db.Select<LevelText>().Select(x => x.Level), Is.EqualTo(new[] { Level.Moderator }));
    }

    /// <summary>
    /// A comment at the end of a SQL text ends there, the condition behind it is no part of the comment.
    /// </summary>
    [Test]
    public void A_Comment_In_A_Sql_Text_Does_Not_Hide_The_Condition()
    {
        this.AddUsers();

        Assert.That(this.Db.UpdateOnly(() => new User { Flags = Sql.Raw<int>("77 -- note") }, x => x.ID == 1), Is.EqualTo(1));
        Assert.That(this.Db.Count<User>(x => x.Flags == 77), Is.EqualTo(1));
    }

    [Test]
    public async Task Insert_Returns_The_Key_Or_The_Number_Of_Rows()
    {
        var user = NewUser("a");
        var results = new[]
        {
            this.Db.Insert(user),
            await this.Db.InsertAsync(user),
            this.Db.Insert(user, true),
            await this.Db.InsertAsync(user, true),
            this.Db.Insert(new UserForum { UserID = 1, ForumID = 2 }, true)
        };

        Assert.Multiple(() =>
        {
            Assert.That(results, Is.EqualTo(new long[] { 1, 1, 3, 4, 1 }));
            Assert.That(user.ID, Is.Zero, "the entity is not changed");
            Assert.That(this.Commands, Has.Count.EqualTo(5), "one statement each, nothing is read before");
        });
    }

    /// <summary>
    /// Without a callback the statements with the same text share a command.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task InsertAll_And_BulkInsert(bool hasCallback)
    {
        this.Db.BeforeExecute = hasCallback ? this.Db.BeforeExecute : null;
        var users = this.CreateUsers();

        var counts = new[]
        {
            this.Db.InsertAll(users),
            await this.Db.InsertAllAsync(users),
            this.Db.BulkInsert(users),
            await this.Db.BulkInsertAsync(users),
            this.Db.InsertAll(new List<User>()),
            this.Db.BulkInsert(new List<User>())
        };

        var rows = this.Db.Select<User>();

        for (var i = 0; i < rows.Count; i++)
        {
            Assert.That(rows[i].ID, Is.EqualTo(i + 1));
            rows[i].ID = (i % 40) + 1;
        }

        Assert.Multiple(() =>
        {
            Assert.That(counts, Is.EqualTo(new[] { 40, 40, 40, 40, 0, 0 }));
            Assert.That(rows, Is.EqualTo(users.Concat(users).Concat(users).Concat(users)).UsingPropertiesComparer());
            Assert.That(this.Db.CurrentTransaction, Is.Null);
        });
    }

    [Test]
    public void BulkInsert_Is_Split_And_Takes_Back_Everything_On_An_Error()
    {
        var roles = Enumerable.Range(0, 1000).Select(i => new Role { Id = new Guid(i, 0, 0, new byte[8]) }).ToList();

        Assert.That(this.Db.BulkInsert(roles), Is.EqualTo(1000));
        Assert.That(this.Commands, Has.Count.EqualTo(Math.Ceiling(1000m / (this.Driver.PreferredParameters / 2))));

        this.Db.DeleteAll<Role>();
        roles.Add(roles[0]);

        Assert.Multiple(() =>
        {
            Assert.That(() => this.Db.BulkInsert(roles), Throws.Exception);
            Assert.That(() => this.Db.InsertAll(roles), Throws.Exception);
            Assert.That(async () => await this.Db.BulkInsertAsync(roles), Throws.Exception);
            Assert.That(async () => await this.Db.InsertAllAsync(roles), Throws.Exception);
            this.Db.BeforeExecute = null;
            Assert.That(() => this.Db.InsertAll(roles), Throws.Exception);
            Assert.That(async () => await this.Db.InsertAllAsync(roles), Throws.Exception);
            Assert.That(this.Db.Count<Role>(), Is.Zero);
            Assert.That(this.Db.CurrentTransaction, Is.Null);
        });
    }

    /// <summary>
    /// A callback can change a command, this must not have an effect on the next one.
    /// </summary>
    [Test]
    public void InsertAll_With_A_Callback_Has_A_New_Command_For_Each_Row()
    {
        var timeouts = new List<int>();
        this.Db.BeforeExecute = command => timeouts.Add(command.CommandTimeout);
        this.Db.AfterExecute = command => command.CommandTimeout = 77;

        this.Db.InsertAll([new Forum { Name = "a" }, new Forum { Name = "b", ParentID = 1 }, new Forum()]);
        this.Db.AfterExecute = null;

        Assert.That(timeouts, Has.Count.EqualTo(3).And.None.EqualTo(77));
        Assert.That(this.Db.Column<string?>(this.Db.From<Forum>().OrderBy(x => x.ID).Select(x => x.Name)), Is.EqualTo(new[] { "a", "b", string.Empty }));
    }

    [Test]
    public async Task Update()
    {
        var users = this.AddUsers();
        users[0].Name = "changed";
        users[1].LastVisit = null;

        var first = this.Db.Update(users[0]);
        var second = await this.Db.UpdateAsync(users[1]);
        var none = this.Db.Update(new User { ID = 99, Name = "x", Joined = Start });
        var many = this.Db.Update(new Forum { Name = "x" }, x => x.ID > 0) + await this.Db.UpdateAsync(new Forum { Name = "x" }, x => x.ID > 0);

        Assert.Multiple(() =>
        {
            Assert.That((first, second, none, many), Is.EqualTo((1, 1, 0, 0)));
            Assert.That(this.Db.Select(this.Db.From<User>().OrderBy(x => x.ID)), Is.EqualTo(users).UsingPropertiesComparer());
        });
    }

    [Test]
    public void Update_And_Delete_Use_The_Whole_Key()
    {
        this.Db.InsertAll([new UserForum { UserID = 1, ForumID = 1 }, new UserForum { UserID = 1, ForumID = 2 }, new UserForum { UserID = 2, ForumID = 2 }]);

        var updated = this.Db.Update(new UserForum { UserID = 1, ForumID = 2, AccessMaskID = 5 });
        var deleted = this.Db.Delete(new UserForum { UserID = 1, ForumID = 1 });

        Assert.Multiple(() =>
        {
            Assert.That((updated, deleted), Is.EqualTo((1, 1)));
            Assert.That(
                this.Db.Select<(int, int, int)>(this.Db.From<UserForum>().OrderBy(x => x.UserID)),
                Is.EqualTo(new[] { (1, 2, 5), (2, 2, 0) }));
        });
    }

    [Test]
    public async Task Nothing_To_Update_Runs_No_Statement()
    {
        using (var transaction = this.Db.BeginTransaction())
        {
            Assert.That(this.Db.Update(new UserRole { UserID = 1, RoleID = 2 }), Is.Zero);
            Assert.That(await this.Db.UpdateAsync(new UserRole { UserID = 1, RoleID = 2 }), Is.Zero);
            transaction.Commit();
        }

        Assert.That(this.Commands, Is.Empty);
        Assert.That(this.Db.CurrentTransaction, Is.Null);
    }

    [Test]
    public async Task UpdateOnly()
    {
        this.AddUsers();
        this.Db.UpdateOnly(() => new User { Email = "new", Flags = 0, RankID = null }, x => x.ID == 5);
        await this.Db.UpdateOnlyAsync(() => new User { Email = "async", Level = Level.Moderator }, x => x.ID == 6);
        var changed = this.Db.SelectByIds<User>(new[] { 5, 6 }).OrderBy(x => x.ID).ToList();

        Assert.Multiple(() =>
        {
            Assert.That((changed[0].Email, changed[0].Flags, changed[0].RankID, changed[0].Name), Is.EqualTo(("new", 0, (int?)null, "User5")));
            Assert.That((changed[1].Email, changed[1].Level, changed[1].RankID), Is.EqualTo(("async", Level.Moderator, (int?)2)));
            Assert.That(this.Db.UpdateOnly(() => new User { BoardID = 9 }), Is.EqualTo(40), "no condition is all rows");
            Assert.That(this.Db.UpdateOnly(() => new User { BoardID = 9 }, null), Is.EqualTo(40));
        });
    }

    [Test]
    public async Task UpdateAdd_And_The_Command_Callback()
    {
        this.AddTopics();
        var timeouts = new List<int>();

        this.Db.UpdateAdd(() => new Topic { Views = 1, PollID = 1 }, x => x.ID <= 2, command => timeouts.Add(command.CommandTimeout = 77));
        await this.Db.UpdateAddAsync(() => new Topic { Views = -2 }, x => x.ID == 1, command => timeouts.Add(command.Parameters.Count));
        this.Db.UpdateOnly(() => new Topic { Flags = 3 }, null, command => timeouts.Add(1));
        await this.Db.UpdateOnlyAsync(() => new Topic { Flags = 3 }, null, command => timeouts.Add(2));

        Assert.Multiple(() =>
        {
            Assert.That(timeouts, Is.EqualTo(new[] { 77, 2, 1, 2 }));
            Assert.That(this.Db.Select<(int, int?)>(this.Db.From<Topic>().OrderBy(x => x.ID).Select(x => new { x.Views, x.PollID })), Is.EqualTo(new[] { (4, (int?)null), (8, 4), (0, null) }));
        });
    }

    [Test]
    public async Task Upsert_With_Condition()
    {
        this.AddUsers();
        var user = NewUser("upsert");

        var updated = this.Db.Upsert(user, x => x.ID == 3);
        Assert.That(this.Commands, Has.Count.EqualTo(1));
        Assert.That(await this.Db.UpsertAsync(user, x => x.ID == 4), Is.False);
        this.Commands.Clear();

        var inserted = this.Db.Upsert(user, x => x.Name == "nobody");
        Assert.That(this.Commands, Has.Count.EqualTo(2), "an UPDATE and an INSERT");
        Assert.That(await this.Db.UpsertAsync(user, x => x.Name == "nobody"), Is.True);

        Assert.Multiple(() =>
        {
            Assert.That((updated, inserted), Is.EqualTo((false, true)));
            Assert.That(this.Db.Column<int>(this.Db.From<User>().Where(x => x.Name == "upsert").OrderBy(x => x.ID).Select(x => x.ID)), Is.EqualTo(new[] { 3, 4, 41, 42 }));
        });
    }

    [Test]
    public async Task Upsert_By_The_Key()
    {
        var user = NewUser("new");
        Assert.That(this.Db.Upsert(user), Is.True);
        Assert.That(this.Commands, Has.Count.EqualTo(1), "a new row needs only the INSERT");
        user.ID = 1;
        user.Name = "changed";
        Assert.That(await this.Db.UpsertAsync(user), Is.False);
        this.Commands.Clear();

        var access = new UserForum { UserID = 1, ForumID = 1, AccessMaskID = 1 };
        Assert.That(this.Db.Upsert(access), Is.True);
        Assert.That(this.Db.Upsert(new UserForum { UserID = 1, ForumID = 2, AccessMaskID = 2 }), Is.True);
        access.AccessMaskID = 7;
        Assert.That(this.Db.Upsert(access), Is.False);
        Assert.That(this.Commands, Has.Count.EqualTo(5));

        // a class with only key columns has nothing to update
        Assert.That(this.Db.Upsert(new UserRole { UserID = 1, RoleID = 1 }), Is.True);
        Assert.That(this.Db.Upsert(new UserRole { UserID = 1, RoleID = 1 }), Is.False);
        Assert.That(await this.Db.UpsertAsync(new UserRole { UserID = 1, RoleID = 1 }, x => x.RoleID == 1), Is.False);

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Single<User>()!.Name, Is.EqualTo("changed"));
            Assert.That(this.Db.Column<int>(this.Quote("SELECT AccessMaskID FROM yaf_UserForum ORDER BY ForumID")), Is.EqualTo(new[] { 7, 2 }));
            Assert.That(this.Db.Count<UserRole>(), Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Delete()
    {
        var users = this.AddUsers();

        var counts = new[]
        {
            this.Db.Delete<User>(x => x.ID == 1),
            await this.Db.DeleteAsync<User>(x => x.ID == 2 || x.ID == 99),
            this.Db.Delete(users[2]),
            await this.Db.DeleteAsync(users[3]),
            this.Db.DeleteById<User>(5),
            await this.Db.DeleteByIdAsync<User>(5),
            this.Db.DeleteByIds<User>(new[] { 6, 7, 99 }),
            await this.Db.DeleteByIdsAsync<User>(Enumerable.Range(1, 8)),
            this.Db.DeleteByIds<User>(new int[0]),
            this.Db.DeleteAll<User>(),
            await this.Db.DeleteAllAsync<User>()
        };

        Assert.That(counts, Is.EqualTo(new[] { 1, 1, 1, 1, 1, 0, 2, 1, 0, 32, 0 }));

        this.AddUsers();
        System.Linq.Expressions.Expression<Func<User, bool>>? all = null;
        Assert.That(this.Db.Delete(all), Is.EqualTo(40), "null is all rows");
    }

    [Test]
    public async Task Delete_By_Query()
    {
        this.AddUsers();
        this.AddTopics();
        var board = 1;
        int? nothing = null;
        var ids = new List<int> { 3, 6, 7, 99 };

        // users 3, 6 and 9 belong to the first board
        Assert.That(this.Db.Delete(this.Db.From<User>().Where(x => x.BoardID == board).And(x => ids.Contains(x.ID))), Is.EqualTo(2));
        board = 2;
        Assert.That(await this.Db.DeleteAsync(this.Db.From<User>().Where(x => x.BoardID == board).And(x => ids.Contains(x.ID))), Is.EqualTo(1));
        Assert.That(this.Db.SelectByIds<User>(ids), Is.Empty);
        Assert.That(this.Db.Count<User>(), Is.EqualTo(37));

        // NULL
        Assert.That(this.Db.Delete(this.Db.From<Topic>().Where(x => x.PollID == nothing).And(x => x.ForumID == 2)), Is.EqualTo(1));
        Assert.That(await this.Db.DeleteAsync(this.Db.From<Topic>().Where(x => x.PollID != nothing)), Is.EqualTo(1));
        Assert.That(this.Db.Column<string>(this.Db.From<Topic>().Select(x => x.TopicName)), Is.EqualTo(new[] { "a" }));

        // the condition comes from another table
        var authors = this.Db.From<Topic>().Where(x => x.ForumID == 1).Select(x => x.UserID);
        Assert.That(this.Db.Delete(this.Db.From<User>().Where(x => !Sql.In(x.ID, authors)).And(x => x.ID < 5).Tag("not an author")), Is.EqualTo(2));
        Assert.That(this.Commands.Last(), Does.StartWith("-- not an author\nDELETE "));
        Assert.That(await this.Db.DeleteAsync(this.Db.From<User>().Where(x => Sql.In(x.ID, authors))), Is.EqualTo(1));
        Assert.That(this.Db.Exists<User>(x => x.ID < 5), Is.False);

        Assert.That(this.Db.Delete(this.Db.From<User>().Where(x => new List<int>().Contains(x.ID))), Is.Zero);
        Assert.That(this.Db.Delete(this.Db.From<User>().Where(this.Quote("UserID = @id"), new { id = 5 }).Or(x => x.Name == "User8")), Is.EqualTo(2));
        Assert.That(this.Db.Count<User>(), Is.EqualTo(32));
    }

    [Test]
    public async Task Delete_By_Query_With_An_Alias_And_Many_Values()
    {
        this.AddUsers();
        this.AddTopics();
        var topics = this.Db.From<Topic>().Where<Topic, User>((t, u) => t.UserID == Sql.Outer(Sql.Alias(u.ID, "u"))).Select(t => Sql.Count("1"));

        Assert.That(this.Db.Delete(this.Db.From<User>("u").Where(u => Sql.Query<int>(topics) == 1)), Is.EqualTo(2));
        Assert.That(await this.Db.DeleteAsync(this.Db.From<User>("u").Where(u => u.ID == 3)), Is.EqualTo(1));

        var ids = Enumerable.Range(11, 3000).ToList();
        Assert.That(this.Db.Delete(this.Db.From<User>().Where(x => ids.Contains(x.ID))), Is.EqualTo(30));
        Assert.That(this.Db.Column<int>(this.Db.From<User>().OrderBy(x => x.ID).Select(x => x.ID)), Is.EqualTo(new[] { 4, 5, 6, 7, 8, 9, 10 }));
    }

    [Test]
    public void Delete_By_Query_With_Another_Part_Runs_No_Statement()
    {
        this.AddUsers();
        var limited = this.Db.From<User>().Where(x => x.ID > 1).OrderBy(x => x.ID).Take(1);

        Assert.Multiple(() =>
        {
            Assert.That(() => this.Db.Delete(limited), Throws.TypeOf<NotSupportedException>());
            Assert.That(async () => await this.Db.DeleteAsync(limited), Throws.TypeOf<NotSupportedException>());
            Assert.That(() => this.Db.Delete(this.Db.From<User>()), Throws.TypeOf<NotSupportedException>());
            Assert.That(async () => await this.Db.DeleteAsync(this.Db.From<User>()), Throws.TypeOf<NotSupportedException>());
            Assert.That(this.Commands, Is.Empty);
        });
    }

    /// <summary>
    /// Without the type argument the calls do not compile, except those with a list and Delete with the base class.
    /// </summary>
    [Test]
    public void A_Query_Is_No_Entity()
    {
        this.AddUsers();
        var query = this.Db.From<User>().Where(x => x.ID == 1);
        Query untyped = query;

        Assert.Multiple(() =>
        {
            foreach (var action in new Action[]
            {
                () => this.Db.Insert<Query<User>>(query),
                () => this.Db.Insert<Query<User>>(query, true),
                () => this.Db.InsertAll([query]),
                () => this.Db.InsertAll(new List<Query<User>>()),
                () => this.Db.BulkInsert([query]),
                () => this.Db.BulkCopy([query]),
                () => this.Db.Update<Query<User>>(query),
                () => this.Db.Update(query, x => true),
                () => this.Db.Upsert<Query<User>>(query),
                () => this.Db.Upsert(query, x => true),
                () => this.Db.Delete(untyped)
            })
            {
                Assert.That(() => action(), Throws.ArgumentException.With.Message.Contains("is a query and no entity"));
            }

            foreach (var action in new Func<Task>[]
            {
                () => this.Db.InsertAsync<Query<User>>(query),
                () => this.Db.InsertAllAsync([query]),
                () => this.Db.BulkInsertAsync([query]),
                () => this.Db.BulkCopyAsync([query]),
                () => this.Db.UpdateAsync<Query<User>>(query),
                () => this.Db.UpdateAsync(query, x => true),
                () => this.Db.UpsertAsync<Query<User>>(query),
                () => this.Db.UpsertAsync(query, x => true),
                () => this.Db.DeleteAsync(untyped)
            })
            {
                Assert.That(async () => await action(), Throws.ArgumentException.With.Message.Contains("is a query and no entity"));
            }

            Assert.That(this.Commands, Is.Empty);
        });
    }

    [Test]
    public async Task Execute()
    {
        this.AddUsers();

        var count = this.Db.Execute(this.Quote("UPDATE yaf_User SET Name = @name WHERE UserID < @id"), new { id = 4, name = "it's @id" });
        var asyncCount = await this.Db.ExecuteAsync(this.Quote("UPDATE yaf_User SET Email = @value WHERE UserID < 3"), new { value = DBNull.Value });
        var level = this.Db.Execute(this.Quote("UPDATE yaf_User SET Rights = @rights WHERE UserID = 1"), new { rights = UserFlags.Guest });
        var asyncLevel = await this.Db.ExecuteAsync(this.Quote("UPDATE yaf_User SET Rights = @rights WHERE UserID = 2"), new { rights = UserFlags.Host });

        Assert.Multiple(() =>
        {
            Assert.That((count, asyncCount, level, asyncLevel), Is.EqualTo((3, 2, 1, 1)));
            Assert.That(this.Db.SingleById<User>(3)!.Name, Is.EqualTo("it's @id"));
            Assert.That(this.Db.Column<string>(this.Quote("SELECT Email FROM yaf_User WHERE UserID < 4 ORDER BY UserID")), Is.EqualTo(new[] { null, null, "3@example.com" }));
            Assert.That(this.Db.Column<UserFlags>(this.Quote("SELECT Rights FROM yaf_User WHERE UserID < 3 ORDER BY UserID")), Is.EqualTo(new[] { UserFlags.Guest, UserFlags.Host }));
            Assert.That(this.Db.Execute(this.Quote("DROP TABLE yaf_Duel")), Is.Zero.Or.Positive);
        });
    }

    private class LevelText
    {
        [PrimaryKey]
        [EnumAsText]
        [StringLength(20)]
        public Level Level { get; set; }
    }
}
