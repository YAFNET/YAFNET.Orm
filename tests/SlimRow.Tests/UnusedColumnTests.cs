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
/// The report of result columns that no property of the class takes.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class UnusedColumnTests(TestDriver driver) : DatabaseTest(driver)
{
    private readonly List<UnusedColumn> found = [];

    private DatabaseConnection reporting = null!;

    [SetUp]
    public void AddRows()
    {
        this.AddUsers();
        this.AddTopics();
        this.found.Clear();
        this.reporting = this.OpenReporting(this.found.Add);
    }

    [TearDown]
    public void Close()
    {
        // null if the database is not available
        this.reporting?.Dispose();
    }

    [Test]
    public async Task A_Projection_With_A_Wrong_Name()
    {
        var query = this.Db.From<Topic>().Where(t => t.ID < 3).OrderBy(t => t.ID).Select(t => new { t.ID, t.TopicName });
        string? sql = null;
        this.reporting.BeforeExecute = command => sql = command.CommandText;

        var rows = this.reporting.Select<Wrong>(query);
        Assert.That(rows.Select(row => (row.ID, row.Topic)), Is.EqualTo(new[] { (1, (string?)null), (2, null) }), "the rule for the rows is the same");
        this.IsReported<Wrong>(sql!, "TopicName");
        Assert.That(sql, Is.EqualTo(query.ToSql().Text));

        await this.reporting.SelectAsync<Wrong>(query);
        this.IsReported<Wrong>(sql!, "TopicName");

        this.reporting.Single<Wrong>(query);
        this.IsReported<Wrong>(sql!, "TopicName");

        await this.reporting.SingleAsync<Wrong>(query);
        this.IsReported<Wrong>(sql!, "TopicName");
    }

    [Test]
    public async Task A_SQL_Text_With_More_Columns()
    {
        var sql = this.Quote("SELECT TopicID, Views AS Clicks, Topic, Flags AS Bits FROM yaf_Topic WHERE TopicID < 0");

        Assert.That(this.reporting.Select<Topic>(sql), Is.Empty);
        this.IsReported<Topic>(sql, "Clicks", "Bits");

        await this.reporting.SelectAsync<Topic>(sql);
        this.IsReported<Topic>(sql, "Clicks", "Bits");

        Assert.That(this.reporting.Single<Topic>(sql), Is.Null);
        this.IsReported<Topic>(sql, "Clicks", "Bits");

        await this.reporting.SingleAsync<Topic>(sql);
        this.IsReported<Topic>(sql, "Clicks", "Bits");
    }

    [Test]
    public void Properties_That_Take_No_Column()
    {
        var sql = this.Quote("SELECT UserID, Name AS Display, Flags AS IsHost, Email AS Missing FROM yaf_User WHERE UserID = 1");

        Assert.That(this.reporting.Select<User>(sql).Single().Display, Is.Empty);
        this.IsReported<User>(sql, "Display", "IsHost", "Missing");
    }

    /// <summary>
    /// The value of the second column is lost too.
    /// </summary>
    [Test]
    public void The_Second_Column_With_The_Same_Name()
    {
        var sql = this.Quote("SELECT t.TopicID, t.UserID, u.UserID, u.Name AS TopicName, t.Topic FROM yaf_Topic t JOIN yaf_User u ON u.UserID = t.UserID");

        Assert.That(this.reporting.Select<Topic>(sql).Select(topic => topic.TopicName), Is.EquivalentTo(new[] { "a", "b" }));
        this.IsReported<Topic>(sql, "UserID", "TopicName");
    }

    [Test]
    public async Task Nothing_Is_Reported_If_Nothing_Is_Lost()
    {
        var join = this.Db.From<Topic>().Join<User>((t, u) => u.ID == t.UserID);
        var projection = join.Clone().Select<Topic, User>((t, u) => new { t.ID, t.TopicName, USERNAME = u.Name });
        var values = this.Db.From<User>().Select(u => new { u.ID, u.Name });
        var db = this.reporting;

        // classes, also the class of a joined table
        db.Select<User>();
        db.Select<User>(u => u.ID < 3);
        db.Select(join);
        db.Select<User>(join);
        db.Select<ReadingTests.TopicRow>(projection);
        db.Select<User>(this.Quote("SELECT * FROM yaf_User"));
        db.Where<User>(new { BoardID = 1 });
        db.SelectByIds<User>(new[] { 1, 2 });
        db.SingleById<User>(1);
        db.LoadSelect<Topic>(t => t.ID == 1);
        await db.SelectAsync(join);
        await db.LoadSingleByIdAsync<Topic>(1);

        // several entities in a row
        Assert.That(db.SelectMulti<Topic, User>(join), Has.Count.EqualTo(2));
        Assert.That(await db.SelectMultiAsync<Topic, User>(join.Clone().Select<Topic, User>((t, u) => new { t, u })), Has.Count.EqualTo(2));

        // tuples and rows without a class
        Assert.That(db.Select<(int Id, string Name)>(values), Has.Count.EqualTo(40));
        Assert.That(await db.SelectAsync<(int Id, string Name)>(values), Has.Count.EqualTo(40));
        db.Single<(int, string)>("SELECT 1, 'a'");
        db.Select<dynamic>(values);

        // values
        db.Select<int>("SELECT 1 AS a, 2 AS b");
        db.Column<int>(values);
        db.ColumnDistinct<int>(values);
        db.Dictionary<int, string>("SELECT 1 AS a, 'x' AS b, 3 AS c");
        db.Lookup<int, string>(values);
        db.Scalar<int>(values);
        db.Count<User>();
        db.RowCount(values);
        db.Exists(values);
        db.Insert(NewUser("new"), true);

        Assert.That(this.found, Is.Empty);
    }

    [Test]
    public void A_Projection_With_A_Whole_Entity()
    {
        var query = this.Db.From<Topic>().Join<User>((t, u) => u.ID == t.UserID).Select<Topic, User>((t, u) => new { Name = u.Name, t });

        Assert.That(this.reporting.Select<Topic>(query), Has.Count.EqualTo(2));
        Assert.That(this.found.Select(column => column.Name), Is.EqualTo(new[] { "Name" }));
    }

    [Test]
    public async Task An_Exception_Of_The_Callback_Leaves_Nothing_Open()
    {
        var error = new TimeoutException("callback");
        using var db = this.OpenReporting(_ => throw error);
        var ended = 0;
        db.AfterExecute = _ => ended++;
        var sql = this.Quote("SELECT TopicID, Views AS Clicks FROM yaf_Topic");

        Assert.That(() => db.Select<Topic>(sql), Throws.Exception.SameAs(error));
        Assert.That(async () => await db.SelectAsync<Topic>(sql), Throws.Exception.SameAs(error));
        Assert.That(() => db.Single<Topic>(sql), Throws.Exception.SameAs(error));
        Assert.That(async () => await db.SingleAsync<Topic>(sql), Throws.Exception.SameAs(error));
        Assert.That(ended, Is.EqualTo(4));
        Assert.That(db.Count<Topic>(), Is.EqualTo(3));

        using (var transaction = db.BeginTransaction())
        {
            db.Insert(new UserRole { UserID = 1, RoleID = 1 });
            Assert.That(() => db.Select<Topic>(sql), Throws.Exception.SameAs(error));
            db.Insert(new UserRole { UserID = 1, RoleID = 2 });
            transaction.Commit();
        }

        await using (var transaction = await db.BeginTransactionAsync())
        {
            await db.InsertAsync(new UserRole { UserID = 1, RoleID = 3 });
            Assert.That(async () => await db.SelectAsync<Topic>(sql), Throws.Exception.SameAs(error));
            await transaction.CommitAsync();
        }

        Assert.That(db.Count<UserRole>(), Is.EqualTo(3));

        // an open reader would lock the table
        Assert.That(() => db.Execute(this.Quote("DELETE FROM yaf_Topic")), Throws.Nothing);
    }

    /// <summary>
    /// Most drivers allow no second command while a reader is open.
    /// </summary>
    [Test]
    public async Task The_Callback_Can_Use_The_Connection()
    {
        DatabaseConnection? db = null;
        using var opened = this.OpenReporting(column => db!.Insert(new Forum { Name = column.Name }));
        db = opened;
        var sql = this.Quote("SELECT TopicID, Views AS Clicks FROM yaf_Topic");

        Assert.That(db.Select<Topic>(sql), Has.Count.EqualTo(3));
        Assert.That(await db.SelectAsync<Topic>(sql), Has.Count.EqualTo(3));
        Assert.That(db.Count<Forum>(x => x.Name == "Clicks"), Is.EqualTo(2));
    }

    /// <summary>
    /// The compiled row readers belong to the dialect, both databases use the same one.
    /// </summary>
    [Test]
    public async Task A_Result_That_Was_Read_Before_Without_The_Callback()
    {
        var sql = this.Quote("SELECT TopicID, Views AS Clicks FROM yaf_Topic");
        this.Db.Select<Topic>(sql);
        await this.Db.SelectAsync<Topic>(sql);
        Assert.That(this.found, Is.Empty);

        this.reporting.Select<Topic>(sql);
        this.IsReported<Topic>(sql, "Clicks");

        this.Db.Select<Topic>(sql);
        Assert.That(this.found, Is.Empty);

        // another new callback
        var others = new List<UnusedColumn>();
        using var other = this.OpenReporting(others.Add);
        await other.SelectAsync<Topic>(sql);
        Assert.That(others, Is.EqualTo(new[] { new UnusedColumn(typeof(Topic), "Clicks", sql) }));
        Assert.That(this.found, Is.Empty);

        // the callback of the database counts, also for a connection that is only wrapped
        using var wrapped = this.reporting.Source.Wrap(this.Db);
        wrapped.Select<Topic>(sql);
        this.IsReported<Topic>(sql, "Clicks");
    }

    [Test]
    public void The_SQL_Is_The_One_That_Ran()
    {
        var changed = this.Quote("SELECT TopicID, Flags AS Bits FROM yaf_Topic");
        this.reporting.BeforeExecute = command => command.CommandText = changed;
        this.reporting.Select<Topic>();

        this.IsReported<Topic>(changed, "Bits");
    }

    [Test]
    public void The_Text_Of_A_Report()
    {
        var column = new UnusedColumn(typeof(Wrong), "TopicName", "SELECT 1");

        Assert.That(column.ToString(), Is.EqualTo($"No property of {typeof(Wrong)} takes the column 'TopicName': SELECT 1"));
    }

    [Test]
    public void Parallel_Use()
    {
        var dialect = this.Driver.CreateDialect();
        var count = 0;
        var silent = new Database(dialect, this.ConnectionString);
        var database = new Database(dialect, this.ConnectionString)
        {
            OnUnusedColumn = column =>
            {
                if (column.Name != "Clicks" || column.ResultType != typeof(Topic))
                {
                    throw new InvalidOperationException(column.ToString());
                }

                System.Threading.Interlocked.Increment(ref count);
            }
        };
        var wrong = this.Quote("SELECT TopicID, Views AS Clicks FROM yaf_Topic");

        Parallel.For(0, 200, new ParallelOptions { MaxDegreeOfParallelism = 16 }, i =>
        {
            using var db = (i % 2 == 0 ? database : silent).Open();

            if (db.Select<Topic>(wrong).Count != 3 || db.Select<User>().Count != 40)
            {
                throw new InvalidOperationException("Wrong rows");
            }
        });

        Assert.That(count, Is.EqualTo(100));
    }

    private DatabaseConnection OpenReporting(Action<UnusedColumn> report)
    {
        return new Database(this.Database.Dialect, this.ConnectionString) { OnUnusedColumn = report }.Open();
    }

    private void IsReported<T>(string sql, params string[] names)
    {
        Assert.That(this.found, Is.EqualTo(names.Select(name => new UnusedColumn(typeof(T), name, sql))));
        this.found.Clear();
    }

    /// <summary>
    /// The property has another name than the one in the projection.
    /// </summary>
    public class Wrong
    {
        public int ID { get; set; }

        public string? Topic { get; set; }
    }
}
