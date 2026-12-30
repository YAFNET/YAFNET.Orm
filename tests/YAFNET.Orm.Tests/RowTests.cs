// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;

using NUnit.Framework;

using YAF.Orm.Attributes;

namespace YAF.Orm.Tests;

/// <summary>
/// Runs the generated SQL and looks at the rows. They have to be the same in all databases.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class RowTests(TestDriver driver) : DatabaseTest(driver)
{
    private List<User> users = null!;

    [SetUp]
    public void AddRows()
    {
        this.users = this.AddUsers();
    }

    /// <summary>
    /// Without NULL a condition has to find the same rows as the lambda finds in the list.
    /// </summary>
    [Test]
    public void Conditions_Find_The_Same_Rows_As_The_Lambda()
    {
        Assert.Multiple(() =>
        {
            foreach (var condition in SampleData.CreateConditions(this.Driver.Round))
            {
                var expected = this.users.Where(condition.Compile()).Select(user => user.ID).ToArray();
                Assert.That(this.FindUsers(condition), Is.EqualTo(expected), condition.ToString());
            }
        });
    }

    /// <summary>
    /// SQLite stores a decimal without a fraction as an integer, and it divides integers without a fraction.
    /// </summary>
    [Test]
    public void The_Quotient_Of_Two_Decimals_Has_A_Fraction()
    {
        this.CreateTable<Ratio>();
        this.Db.InsertAll([new Ratio { ID = 1, Part = 5, Whole = 2, Number = 2 }, new Ratio { ID = 2, Part = -7, Whole = 2, Number = 2 }]);

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Column<decimal>(this.Db.From<Ratio>().OrderBy(x => x.ID).Select(x => x.Part / x.Whole)), Is.EqualTo(new[] { 2.5m, -3.5m }));
            Assert.That(this.Db.Column<decimal>(this.Db.From<Ratio>().OrderBy(x => x.ID).Select(x => x.Part / x.Number)), Is.EqualTo(new[] { 2.5m, -3.5m }));
            Assert.That(this.Db.Column<decimal>(this.Db.From<Ratio>().OrderBy(x => x.ID).Select(x => x.Part / 2)), Is.EqualTo(new[] { 2.5m, -3.5m }));
            Assert.That(this.Db.Column<decimal>(this.Db.From<Ratio>().OrderBy(x => x.ID).Select(x => (x.Part + x.Whole) / x.Whole)), Is.EqualTo(new[] { 3.5m, -2.5m }));
            Assert.That(this.Db.Column<double>(this.Db.From<Ratio>().OrderBy(x => x.ID).Select(x => (double)x.Part / (double)x.Whole)), Is.EqualTo(new[] { 2.5, -3.5 }));
            Assert.That(this.Db.Column<double>(this.Db.From<Ratio>().OrderBy(x => x.ID).Select(x => ((double)x.Part + (double)x.Whole) / (double)x.Whole)), Is.EqualTo(new[] { 3.5, -2.5 }));
            Assert.That(this.Db.Column<decimal>(this.Db.From<Ratio>().Where(x => x.ID == 1).Select(x => Sql.Sum(x.Part) / Sql.Sum(x.Whole))), Is.EqualTo(new[] { 2.5m }));
            Assert.That(this.Db.Count<Ratio>(x => x.Part / x.Whole > 2.2m), Is.EqualTo(1));
        });
    }

    /// <summary>
    /// A NULL in a joined text is an empty text like in C#.
    /// </summary>
    [Test]
    public void A_Joined_Text_Is_Never_Null()
    {
        var user = NewUser("null");
        user.Email = null;
        this.Db.Insert(user);

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Scalar<User, string>(x => x.Email + "!", x => x.Name == "null"), Is.EqualTo("!"));
            Assert.That(this.Db.Scalar<User, string>(x => x.Name + "-" + x.Email, x => x.Name == "null"), Is.EqualTo("null-"));
            Assert.That(this.FindUsers(x => x.Name + x.Email == "null"), Is.EqualTo(new[] { 41 }));
        });
    }

    /// <summary>
    /// The databases calculate with the types of the columns, so an int stays one without a CAST.
    /// </summary>
    [Test]
    public void A_Long_Is_Calculated_With_64_Bits()
    {
        this.CreateTable<Amount>();
        this.Db.InsertAll([
            new Amount { ID = 1, Small = 2000000000, Factor = 3, Large = 7 },
            new Amount { ID = 2, Small = 2000000000, Factor = 3, Large = 7 }]);

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Scalar<Amount, long>(x => (long)x.Small * x.Factor, x => x.ID == 1), Is.EqualTo(6000000000));
            Assert.That(this.Db.Scalar<Amount, long>(x => (x.Factor > 1 ? (long)x.Small : 1L) * x.Factor, x => x.ID == 1), Is.EqualTo(6000000000));
            Assert.That(this.Db.Scalar<Amount, long>(x => Sql.Sum((long)x.Small)), Is.EqualTo(4000000000));
            Assert.That(this.Db.Scalar<Amount, long>(x => Sql.Max((long)x.Small) * 3), Is.EqualTo(6000000000));
            Assert.That(this.Db.Count<Amount>(x => (long)x.Small * x.Factor == 6000000000), Is.EqualTo(2));
        });
    }

    /// <summary>
    /// PostgreSQL has a decimal for the sum of a BIGINT, it would be divided with a fraction.
    /// </summary>
    [Test]
    public void The_Sum_Of_A_Long_Is_An_Integer()
    {
        this.CreateTable<Amount>();
        this.Db.Insert(new Amount { ID = 1, Small = 7, Large = 7 });

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Scalar<Amount, long>(x => Sql.Sum(x.Large) / 2 * 2), Is.EqualTo(6));
            Assert.That(this.Db.Scalar<Amount, long>(x => Sql.Sum((long)x.Small) / 2 * 2), Is.EqualTo(6));
        });
    }

    /// <summary>
    /// SQL Server cuts off the average of integers. A NULL is no value, it does not count.
    /// </summary>
    [Test]
    public async Task Averages()
    {
        this.Db.Insert(NewUser("null"));
        this.Db.InsertAll([
            new Attachment { Bytes = 5000000000, Size = 0.5, Small = -1, Tiny = 1 },
            new Attachment { Bytes = 5000000001, Size = 1, Small = -2, Tiny = 2 },
            new Attachment { Bytes = 5000000001, Small = -2 }]);

        Assert.That(await Same(this.Db.Scalar<User, double?>(x => Sql.Avg(x.ID), x => x.ID <= 40), this.Db.ScalarAsync<User, double?>(x => Sql.Avg(x.ID), x => x.ID <= 40)), Is.EqualTo(20.5));
        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Scalar<User, double?>(x => Sql.Avg(x.RankID)), Is.EqualTo(1.5));
            Assert.That(this.Db.Scalar<User, decimal?>(x => Sql.Avg(x.Points), x => x.ID <= 40), Is.EqualTo(5.125m));
            Assert.That(this.Db.Scalar<User, double?>(x => Sql.Avg(x.ID * 3 - x.ID), x => x.ID <= 2), Is.EqualTo(3));
            Assert.That(this.Db.Scalar<User, double?>(x => Sql.Avg(x.IsActive ? 1 : 0), x => x.ID <= 40), Is.EqualTo(0.5));
            Assert.That(this.Db.Scalar<User, double?>(x => Sql.Avg(x.ID) / 2, x => x.ID <= 2), Is.EqualTo(0.75));
            Assert.That(this.Db.Scalar<Attachment, double?>(x => Sql.Avg(x.Bytes)), Is.EqualTo(5000000000.6666667).Within(0.001));
            Assert.That(this.Db.Scalar<Attachment, double?>(x => Sql.Avg(x.Size)), Is.EqualTo(0.75));
            Assert.That(this.Db.Scalar<Attachment, double?>(x => Sql.Avg(x.Small)), Is.EqualTo(-1.6666667).Within(0.0001));
            Assert.That(this.Db.Scalar<Attachment, double?>(x => Sql.Avg(x.Tiny)), Is.EqualTo(1.5));

            // without a value
            Assert.That(this.Db.Scalar<User, double?>(x => Sql.Avg(x.ID), x => x.ID > 99), Is.Null);
            Assert.That(this.Db.Scalar<User, decimal?>(x => Sql.Avg(x.Points), x => x.ID > 99), Is.Null);
            Assert.That(this.Db.Scalar<User, double?>(x => Sql.Avg(x.RankID), x => x.Name == "null"), Is.Null);
        });

        var query = this.Db.From<User>()
            .Where(x => x.ID <= 40)
            .GroupBy(x => x.BoardID)
            .Having(x => Sql.Avg(x.ID) > 20 && Sql.Avg(x.Points) < 100.5m)
            .OrderByDescending(x => Sql.Avg(x.ID))
            .Select(x => new { x.BoardID, Average = Sql.Avg(x.ID) });
        var expected = this.users
            .GroupBy(x => x.BoardID)
            .Select(x => (x.Key, Average: x.Average(user => user.ID)))
            .Where(x => x.Average > 20)
            .OrderByDescending(x => x.Average)
            .ToList();

        Assert.That(expected, Is.Not.Empty);
        Assert.That(this.Db.Select<(int, double)>(query), Is.EqualTo(expected));
        Assert.That(this.Db.Select<(int, double)>(query.ToInlineSql()), Is.EqualTo(expected));
    }

    /// <summary>
    /// The order of the texts is not certain, so they are compared without it.
    /// </summary>
    [Test]
    public async Task Joined_Texts()
    {
        if (this.Driver.Name == "SqlServer")
        {
            Assert.That(() => this.Db.Scalar<User, string?>(x => Sql.Join(x.Name, ",")), Throws.TypeOf<NotSupportedException>().With.Message.Contains("2017"));
            return;
        }

        var query = this.Db.From<User>()
            .GroupBy(x => x.BoardID)
            .Having(x => Sql.Join(x.Name, "; ") != "nobody")
            .OrderBy(x => x.BoardID)
            .Select(x => new { x.BoardID, Names = Sql.Join(x.Name, "; ") });

        string Sort(string? text) => string.Join("; ", text!.Split(["; "], StringSplitOptions.None).OrderBy(x => x, StringComparer.Ordinal));

        var rows = (await Same(this.Db.Select<(int Board, string Names)>(query), this.Db.SelectAsync<(int Board, string Names)>(query))).Select(x => (x.Board, Sort(x.Names)));
        var expected = this.users.GroupBy(x => x.BoardID).OrderBy(x => x.Key).Select(x => (x.Key, Sort(string.Join("; ", x.Select(user => user.Name))))).ToList();
        Assert.That(rows, Is.EqualTo(expected));
        Assert.That(this.Db.Select<(int Board, string Names)>(query.ToInlineSql()).Select(x => (x.Board, Sort(x.Names))), Is.EqualTo(expected));

        this.Db.InsertAll([new Topic { TopicName = "a" }, new Topic(), new Topic { TopicName = string.Empty }]);
        Assert.Multiple(() =>
        {
            // NULL is left out, an empty text is not
            Assert.That(this.Db.Scalar<Topic, string?>(x => Sql.Join(x.TopicName, "'\\,")), Is.AnyOf("a'\\,", "'\\,a"));
            Assert.That(this.Db.Scalar<Topic, string?>(x => Sql.Join(x.TopicName, string.Empty)), Is.EqualTo("a"));
            Assert.That(this.Db.Scalar<Topic, string?>(x => Sql.Join(x.TopicName, ","), x => x.TopicName == null), Is.Null);
            Assert.That(this.Db.Scalar<Topic, string?>(x => Sql.Join(x.TopicName, ","), x => x.ID > 99), Is.Null);
        });

        if (this.Db.Dialect.Kind != DatabaseKind.MySql)
        {
            // more than 8000 bytes
            this.Db.InsertAll(Enumerable.Range(0, 200).Select(_ => new Message { Text = new string('x', 60) }));
            Assert.That(this.Db.Scalar<Message, string?>(x => Sql.Join(x.Text, ","))!.Length, Is.EqualTo((200 * 61) - 1));
        }
    }

    /// <summary>
    /// From some length on SQL Server gets the list in another form.
    /// </summary>
    [TestCase(99)]
    [TestCase(100)]
    [TestCase(1001)]
    [TestCase(5000)]
    public void Long_Lists_Of_Integers(int count)
    {
        int?[] ids = [.. Enumerable.Range(-count + 10, count).Select(x => (int?)x)];
        var longs = ids.Select(x => (long)x!).Concat([5000000000]).ToArray();
        int[] some = [.. ids.Select(x => Math.Min(x!.Value, 0)), 3, 5];
        this.Db.Insert(NewUser("rank", -1));
        this.Db.Insert(new Attachment { Bytes = 5000000000 });

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Select<User>(x => Sql.In(x.ID, some)).Select(x => x.ID), Is.EquivalentTo(new[] { 3, 5 }));
            Assert.That(this.Db.Count<User>(x => ids.Contains(x.ID)), Is.EqualTo(9));
            Assert.That(this.Db.Count<User>(x => !ids.Contains(x.ID)), Is.EqualTo(32));
            Assert.That(this.Db.Count<User>(x => ids.Contains(x.RankID)), Is.EqualTo(this.Db.Count<User>(x => x.RankID != null)));
            Assert.That(this.Db.Count<User>(x => ids.Concat(new int?[] { null }).Contains(x.RankID)), Is.EqualTo(41));
            Assert.That(this.Db.SelectByIds<User>(longs), Has.Count.EqualTo(9));
            Assert.That(this.Db.Count<Attachment>(x => longs.Contains(x.Bytes)), Is.EqualTo(1));
        });
    }

    [Test]
    public void The_Remainder_Of_A_Fraction()
    {
        this.CreateTable<Ratio>();
        this.Db.InsertAll([
            new Ratio { ID = 1, Part = 5.5m, Whole = 2, Number = 7, Real = 5.5, Divisor = 2 },
            new Ratio { ID = 2, Part = -5.5m, Whole = 2, Number = 7, Real = -5.5, Divisor = 2 },
            new Ratio { ID = 3, Part = 0.3m, Whole = 0.1m, Number = 7, Real = 4, Divisor = 2.5 }]);

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Column<decimal>(this.Db.From<Ratio>().OrderBy(x => x.ID).Select(x => x.Part % x.Whole)), Is.EqualTo(new[] { 1.5m, -1.5m, 0 }));
            Assert.That(this.Db.Column<double>(this.Db.From<Ratio>().OrderBy(x => x.ID).Select(x => x.Real % x.Divisor)), Is.EqualTo(new[] { 1.5, -1.5, 1.5 }));
            Assert.That(this.Db.Column<double>(this.Db.From<Ratio>().OrderBy(x => x.ID).Select(x => (x.Real + 1) % 2.5 * 2)), Is.EqualTo(new[] { 3.0, -4, 0 }));
            Assert.That(this.Db.Count<Ratio>(x => x.Part % 1m == 0.5m), Is.EqualTo(1));
            Assert.That(this.Db.Count<Ratio>(x => x.Part > 0 && x.Part % 0.1m == 0), Is.EqualTo(2));
            Assert.That(this.Db.Column<int>(this.Db.From<Ratio>().Where(x => x.ID == 1).Select(x => x.Number % 4)), Is.EqualTo(new[] { 3 }));
        });
    }

    /// <summary>
    /// A database that ignores upper and lower case accepts "DE" as a reference to "de".
    /// </summary>
    [Test]
    public void References_Are_Found_Like_The_Database_Compares()
    {
        this.Db.CreateTable<Country>();
        this.Db.CreateTable<City>();
        this.Db.InsertAll([new Country { Code = "de", Name = "Germany" }, new Country { Code = "fr", Name = "France" }]);
        var ignoresCase = this.Db.Count<Country>(x => x.Code == "DE") == 1;

        if (!ignoresCase)
        {
            this.Db.Insert(new Country { Code = "DE", Name = "other" });
        }

        this.Db.InsertAll([
            new City { ID = 1, CountryCode = "DE" }, new City { ID = 2, CountryCode = "de" }, new City { ID = 3, CountryCode = "fr" }, new City { ID = 4 }]);

        var cities = this.Db.LoadSelect<City>(this.Db.From<City>().OrderBy(x => x.ID));
        var countries = this.Db.LoadSelect<Country>(x => x.Name != "other").OrderBy(x => x.Name).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(cities.Select(x => x.Country?.Name), Is.EqualTo(new[] { ignoresCase ? "Germany" : "other", "Germany", "France", null }));
            Assert.That(countries.Select(x => x.Cities.Count), Is.EqualTo(new[] { 1, ignoresCase ? 2 : 1 }));
        });
    }

    /// <summary>
    /// SQL Server allows 2098 parameters.
    /// </summary>
    [Test]
    public void References_With_Many_Keys()
    {
        this.Db.CreateTable<Owner>();
        this.Db.CreateTable<Item>();
        var owners = Enumerable.Range(0, 2500).Select(_ => new Owner { ID = Guid.NewGuid() }).ToList();
        this.Db.BulkInsert(owners);
        this.Db.BulkInsert(owners.Select((owner, i) => new Item { ID = i, OwnerID = owner.ID }));

        Assert.That(this.Db.LoadSelect<Item>().Count(x => x.Owner?.ID == x.OwnerID), Is.EqualTo(owners.Count));
    }

    [Test]
    public void Null_Has_The_Meaning_Of_Sql()
    {
        this.Db.InsertAll([NewUser("null"), NewUser("b", 3)]);
        int? nothing = null;

        Assert.Multiple(() =>
        {
            Assert.That(this.FindUsers(x => x.Name == "null"), Is.EqualTo(new[] { 41 }));
            Assert.That(this.FindUsers(x => x.RankID == nothing), Is.EqualTo(new[] { 41 }));
            Assert.That(this.FindUsers(x => x.RankID != 3 && x.ID > 40), Is.Empty);
            Assert.That(this.FindUsers(x => (x.RankID ?? 0) != 3 && x.ID > 40), Is.EqualTo(new[] { 41 }));
            Assert.That(this.FindUsers(x => !new[] { nothing }.Contains(x.RankID) && x.ID > 40), Is.EqualTo(new[] { 42 }));
        });
    }

    [Test]
    public void Special_Characters_Are_Found()
    {
        string[] names = ["100%", "a_b", "[SOLVED]", "wow!", "it's", @"back\slash", "Ärger ÖÜ", "$1 @p0", "Straße", "-- /* # `a`", "\"quoted\""];
        this.Db.InsertAll(names.Select(name => NewUser(name + " x", 1)));

        Assert.Multiple(() =>
        {
            for (var i = 0; i < names.Length; i++)
            {
                var name = names[i];
                int[] expected = [41 + i];
                Assert.That(this.FindUsers(x => x.Name.Contains(name)), Is.EqualTo(expected), name);
                Assert.That(this.FindUsers(x => x.Name.StartsWith(name)), Is.EqualTo(expected), name);
                Assert.That(this.FindUsers(x => x.Name.ToLower().Contains(name.ToLower())), Is.EqualTo(expected), name);
                Assert.That(this.FindUsers(x => x.Name.ToUpper() == (name + " x").ToUpper()), Is.EqualTo(expected).Or.Empty, name);
                Assert.That(this.FindUsers(x => x.Name == name + " x"), Is.EqualTo(expected), name);
            }
        });
    }

    [Test]
    public void Long_Lists()
    {
        var ids = Enumerable.Range(38, 5000).ToArray();
        var names = Enumerable.Range(38, 2000).Select(i => "User" + i).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(this.FindUsers(x => Sql.In(x.ID, ids)), Is.EqualTo(new[] { 38, 39, 40 }));
            Assert.That(this.FindUsers(x => Sql.In(x.Name, names)), Is.EqualTo(new[] { 38, 39, 40 }));
            Assert.That(this.FindUsers(x => Sql.In(x.ID, new List<int>())), Is.Empty);
        });
    }

    [Test]
    public void Paging()
    {
        var query = this.Db.From<User>().OrderBy(x => x.ID).Select(x => x.ID);

        Assert.Multiple(() =>
        {
            Assert.That(this.ReadColumn(query.Clone().Limit(5, 2)), Is.EqualTo(new[] { 6, 7 }));
            Assert.That(this.ReadColumn(query.Clone().Skip(38)), Is.EqualTo(new[] { 39, 40 }));
            Assert.That(this.ReadColumn(query.Clone().Take(0)), Is.Empty);
            Assert.That(this.ReadColumn(query.Clone().Skip(5).Take(0)), Is.Empty);
            Assert.That(this.Db.RowCount(query.Clone().Limit(38, 10)), Is.EqualTo(2));
            Assert.That(this.Db.RowCount(query), Is.EqualTo(40));
            Assert.That(this.Db.RowCount(this.Db.From<User>().SelectDistinct(x => x.BoardID)), Is.EqualTo(3));
            Assert.That(this.Db.RowCount(this.Db.From<User>().GroupBy(x => x.BoardID).Select(x => Sql.Count("1"))), Is.EqualTo(3));
            Assert.That(this.Db.RowCount(this.Db.From<User>().Select(x => Sql.Max(x.ID))), Is.EqualTo(1));
        });
    }

    [Test]
    public void Groups()
    {
        var query = this.Db.From<User>()
            .GroupBy(x => new { Flag = x.Flags & 1, x.BoardID })
            .Having(x => Sql.Sum(x.ID) > 145)
            .OrderBy(x => x.BoardID)
            .Select(x => new { Flag = x.Flags & 1, x.BoardID, Highest = Sql.Max(x.ID), Sum = Sql.Sum(x.ID), Count = Sql.Count("*") });

        var expected = this.users
            .GroupBy(x => (Flag: x.Flags & 1, x.BoardID))
            .Where(x => x.Sum(user => user.ID) > 145)
            .OrderBy(x => x.Key.BoardID)
            .Select(x => (x.Key.Flag, x.Key.BoardID, x.Max(user => user.ID), x.Sum(user => user.ID), x.Count()))
            .ToList();

        Assert.That(expected, Is.Not.Empty);
        Assert.That(this.Db.Select<(int, int, int, int, int)>(query), Is.EquivalentTo(expected));
    }

    [Test]
    public void Union_All()
    {
        var first = this.Db.From<User>().Where(x => x.ID <= 2).Select(x => new { x.ID, x.Name });
        var second = this.Db.From<User>().OrderByDescending(x => x.ID).Take(2).Select(x => new { x.ID, x.Name });
        var union = first.Clone().UnionAll(second).OrderByDescending(x => x.ID);

        Assert.Multiple(() =>
        {
            Assert.That(this.ReadColumn(union), Is.EqualTo(new[] { 40, 39, 2, 1 }));
            Assert.That(this.ReadColumn(union.Clone().Limit(1, 2)), Is.EqualTo(new[] { 39, 2 }));
            Assert.That(this.Db.RowCount(union.Clone().Take(3)), Is.EqualTo(3));
        });
    }

    [Test]
    public void Subqueries_And_Joins()
    {
        this.Db.InsertAll([new Forum { Name = "Root" }, new Forum { Name = "Child", ParentID = 1 }]);
        this.Db.InsertAll(
        [
            new Topic { ForumID = 1, UserID = 1, TopicName = "one" },
            new Topic { ForumID = 2, UserID = 2, TopicName = "two" },
            new Topic { ForumID = 2, UserID = 99, TopicName = "three" }
        ]);
        this.Db.InsertAll([new Message { TopicID = 1, UserID = 1 }, new Message { TopicID = 1, UserID = 2 }, new Message { TopicID = 2, UserID = 2 }]);

        var count = this.Db.From<Message>().Where<Message, Topic>((m, t) => m.TopicID == Sql.Outer(t.ID) && m.UserID < 5).Select(m => Sql.Count("1"));
        var query = this.Db.From<Topic>()
            .LeftJoin<User>((t, u) => u.ID == t.UserID)
            .Join<Forum>((t, f) => f.ID == t.ForumID)
            .LeftJoin<Forum, Forum>((f, p) => p.ID == f.ParentID, "parent")
            .OrderBy(t => t.ID)
            .Where(t => t.ID < 10)
            .Select<Topic, User, Forum, Forum>((t, u, f, p) => new { t.TopicName, u.Name, Forum = f.Name, Parent = p.Name, Messages = Sql.Query<int>(count) });

        (string?, string?, string, string?, int)[] expected =
        [
            ("one", "User1", "Root", null, 2),
            ("two", "User2", "Child", "Root", 1),
            ("three", null, "Child", "Root", 0)
        ];

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Select<(string?, string?, string, string?, int)>(query), Is.EqualTo(expected));
            Assert.That(this.Db.Select<(string?, string?, string, string?, int)>(query.ToInlineSql()), Is.EqualTo(expected));
            Assert.That(this.FindUsers(u => Sql.In(u.ID, this.Db.From<Message>().Select(m => m.UserID))), Is.EqualTo(new[] { 1, 2 }));
        });

        this.Db.UpdateOnly(() => new Topic { Views = Sql.Query<int>(count) });
        this.Db.UpdateAdd(() => new Topic { Views = 10 }, t => t.ID == 1);
        this.Db.Delete<Topic>(t => !Sql.In(t.UserID, this.Db.From<User>().Select(u => u.ID)));

        Assert.That(this.ReadColumn(this.Db.From<Topic>().OrderBy(t => t.ID).Select(t => t.Views)), Is.EqualTo(new[] { 12, 1 }));
    }

    [TestCase("fa-IR")]
    [TestCase("tr-TR")]
    public void Other_Cultures(string culture)
    {
        using var scope = new CultureScope(culture);
        var date = this.Driver.Round(Start.AddHours(7).AddTicks(7));

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Select<User>(), Is.EqualTo(this.users).UsingPropertiesComparer());
            Assert.That(this.FindUsers(x => x.Joined == date), Is.EqualTo(new[] { 7 }));
            Assert.That(this.FindUsers(x => x.Points == 1.25m), Is.EqualTo(new[] { 5 }));
            Assert.That(this.FindUsers(x => x.ID == -5 + 10), Is.EqualTo(new[] { 5 }));
            Assert.That(this.FindUsers(x => x.Name.ToUpper() == "Useri".Replace("i", "1").ToUpper()), Is.EqualTo(new[] { 1 }));
        });
    }

    [TestCase("minute", "2026-12-02 10:00:00", "2026-12-02 12:05:00")]
    [TestCase("minute", "2026-12-02 10:00:00", "2026-12-02 12:04:59.990")]
    [TestCase("minute", "2026-12-02 12:05:00", "2026-12-02 10:00:00.5")]
    [TestCase("day", "2026-12-02 23:00:00", "2026-12-03 01:00:00")]
    [TestCase("day", "2026-12-02 23:00:00", "2026-12-04 23:00:00")]
    [TestCase("day", "2026-02-28 00:00:00.1234567", "2026-03-01 00:00:00.1234567")]
    [TestCase("day", "2026-03-01 00:00:00", "2026-02-26 12:00:00")]
    public void Date_Diff(string part, string from, string to)
    {
        var dialect = this.Db.Dialect;
        var start = this.Driver.Round(DateTime.Parse(from, System.Globalization.CultureInfo.InvariantCulture));
        var end = this.Driver.Round(DateTime.Parse(to, System.Globalization.CultureInfo.InvariantCulture));
        var difference = end - start;
        var expected = (int)(part == "day" ? difference.TotalDays : difference.TotalMinutes);
        this.Db.UpdateOnly(() => new User { Joined = start, LastVisit = end }, x => x.ID == 1);

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Scalar<int>("SELECT " + dialect.DateDiff(part, dialect.QuoteValue(start), dialect.QuoteValue(end))), Is.EqualTo(expected));
            Assert.That(
                this.Db.Scalar<int>(this.Quote("SELECT " + dialect.DateDiff(part, "Joined", "LastVisit") + " FROM yaf_User WHERE UserID = 1")),
                Is.EqualTo(expected));
        });
    }

    [Test]
    public void Utc_Now()
    {
        var date = this.Db.Scalar<DateTime>("SELECT " + this.Db.Dialect.UtcNow);

        Assert.That(date, Is.EqualTo(DateTime.UtcNow).Within(TimeSpan.FromMinutes(1)));
        Assert.That(date.Kind, Is.EqualTo(DateTimeKind.Utc));
        Assert.That(this.Db.Execute(this.Quote("UPDATE yaf_User SET LastVisit = ") + this.Db.Dialect.UtcNow), Is.EqualTo(40));
        Assert.That(this.Db.Count<User>(x => x.LastVisit > DateTime.UtcNow.AddMinutes(-1) && x.LastVisit < DateTime.UtcNow.AddMinutes(1)), Is.EqualTo(40));
    }

    [Test]
    public void Flags_And_Null_In_A_Text()
    {
        var dialect = this.Db.Dialect;

        Assert.Multiple(() =>
        {
            Assert.That(
                this.Db.Single<(bool, bool)>($"SELECT {dialect.FlagCondition("6 & 4")}, {dialect.FlagCondition("6 & 1")}"),
                Is.EqualTo((true, false)));
            Assert.That(this.Db.Scalar<int>($"SELECT {dialect.IsNull("NULL", "5")}"), Is.EqualTo(5));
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

        SqlStatement Build(int i)
        {
            return this.Db.From<Topic>().Join<User>((t, u) => t.UserID == u.ID).Where<Topic, User>((t, u) => t.ID == i && u.Name.Contains(i.ToString())).ToSql();
        }
    }

    /// <summary>
    /// The servers keep a table that is not in the schema of the tests.
    /// </summary>
    private void CreateTable<T>()
    {
        this.Db.DropTable<T>();
        this.Db.CreateTable<T>();
    }

    private int[] FindUsers(Expression<Func<User, bool>> condition)
    {
        return this.ReadColumn(this.Db.From<User>().Where(condition).OrderBy(x => x.ID).Select(x => x.ID));
    }

    /// <summary>
    /// Reads the first column, once with parameters and once with the values in the text. Both have to give the same.
    /// </summary>
    private int[] ReadColumn(Query query)
    {
        int[] result = [.. this.Db.Column<int>(query)];
        int[] inline = [.. this.Db.Column<int>(query.ToInlineSql())];

        return result.SequenceEqual(inline)
            ? result
            : throw new InvalidOperationException($"{query.ToSql()} and {query.ToInlineSql()} give different rows.");
    }

    private class Ratio
    {
        [PrimaryKey]
        public int ID { get; set; }

        public decimal Part { get; set; }

        public decimal Whole { get; set; }

        public int Number { get; set; }

        public double Real { get; set; }

        public double Divisor { get; set; }
    }

    private class Amount
    {
        [PrimaryKey]
        public int ID { get; set; }

        public int Small { get; set; }

        public int Factor { get; set; }

        public long Large { get; set; }
    }

    private class Country
    {
        [PrimaryKey]
        [StringLength(10)]
        public string Code { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        [Reference]
        public List<City> Cities { get; set; } = [];
    }

    private class City
    {
        [PrimaryKey]
        public int ID { get; set; }

        [References(typeof(Country))]
        [StringLength(10)]
        public string? CountryCode { get; set; }

        [Reference]
        public Country? Country { get; set; }
    }

    private class Owner
    {
        [PrimaryKey]
        public Guid ID { get; set; }
    }

    private class Item
    {
        [PrimaryKey]
        public int ID { get; set; }

        [References(typeof(Owner))]
        public Guid OwnerID { get; set; }

        [Reference]
        public Owner? Owner { get; set; }
    }

    [Test]
    public void Parameters_With_A_Hidden_Property()
    {
        Assert.That(this.Db.Scalar<int>(this.Quote("SELECT COUNT(*) FROM yaf_User WHERE Name = @Id"), new NamedArguments { Id = "User5" }), Is.EqualTo(1));
    }

    private class Arguments
    {
        public int Id { get; set; }
    }

    private class NamedArguments : Arguments
    {
        public new string Id { get; set; } = string.Empty;
    }

    /// <summary>
    /// The type DATETIME of SQL Server starts in 1753.
    /// </summary>
    [Test]
    public void The_Smallest_Date_In_A_Condition()
    {
        var limit = Start.AddYears(10);
        var some = this.users.Where(x => x.LastVisit != null).Select(x => x.ID).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(this.FindUsers(x => x.LastVisit > DateTime.MinValue), Is.EqualTo(some));
            Assert.That(this.FindUsers(x => x.LastVisit == DateTime.MinValue), Is.Empty);
            Assert.That(this.FindUsers(x => x.LastVisit.GetValueOrDefault() < limit), Has.Length.EqualTo(40));
            Assert.That(this.FindUsers(x => x.LastVisit.GetValueOrDefault() == default(DateTime)), Has.Length.EqualTo(40 - some.Length));
        });
    }

    /// <summary>
    /// The databases compare the text of an expression, so the values of a list need the same parameters each time.
    /// </summary>
    [Test]
    public void Groups_With_A_List()
    {
        int[] ids = [1, 2, 3];
        var groups = this.Db.From<User>().GroupBy(x => ids.Contains(x.ID)).Select(x => new { Count = Sql.Count("*"), IsKnown = ids.Contains(x.ID) });
        var distinct = this.Db.From<User>().OrderBy(x => ids.Contains(x.ID)).SelectDistinct(x => ids.Contains(x.ID));

        Assert.That(this.ReadColumn(groups), Is.EquivalentTo(new[] { 3, 37 }));
        Assert.That(this.Db.Column<bool>(distinct), Is.EqualTo(new[] { false, true }));
    }

    [Test]
    public void The_Case_Of_A_Parameter_Has_No_Meaning()
    {
        Assert.That(this.Db.Scalar<int>("SELECT @Number + @number + @p0", new { NUMBER = 3, P0 = 1 }), Is.EqualTo(7));
        Assert.That(this.Db.Scalar<int>("SELECT @1 + @_a", new Dictionary<string, object?> { ["1"] = 3, ["_a"] = 1 }), Is.EqualTo(4));
    }
}
