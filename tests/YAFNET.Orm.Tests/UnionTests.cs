// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

namespace YAF.Orm.Tests;

/// <summary>
/// UNION and UNION ALL. All databases have to read them from left to right.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class UnionTests(TestDriver driver) : DatabaseTest(driver)
{
    [SetUp]
    public void AddRows()
    {
        this.AddUsers();
    }

    [Test]
    public void Union_Leaves_Out_Equal_Rows()
    {
        Assert.Multiple(() =>
        {
            Assert.That(this.Read(this.Ids(1, 2).Union(this.Ids(2, 3))), Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(this.Read(this.Ids(1, 2).UnionAll(this.Ids(2, 3))), Is.EqualTo(new[] { 1, 2, 2, 3 }));

            // rows that are twice in one of the queries are left out, too
            var boards = this.Db.From<User>().Where(x => x.ID <= 6).Select(x => x.BoardID);
            Assert.That(this.Read(boards.Union(this.Ids(1, 1))), Is.EqualTo(new[] { 1, 2, 3 }));
        });
    }

    [Test]
    public void Mixed_Unions_Are_Read_From_Left_To_Right()
    {
        Assert.Multiple(() =>
        {
            Assert.That(this.Read(this.Ids(1, 2).UnionAll(this.Ids(2, 3)).Union(this.Ids(3, 4))), Is.EqualTo(new[] { 1, 2, 3, 4 }));
            Assert.That(this.Read(this.Ids(1, 2).Union(this.Ids(2, 3)).UnionAll(this.Ids(3, 4))), Is.EqualTo(new[] { 1, 2, 3, 3, 4 }));
            Assert.That(
                this.Read(this.Ids(1, 2).UnionAll(this.Ids(1, 2)).Union(this.Ids(2, 3)).UnionAll(this.Ids(3, 4))),
                Is.EqualTo(new[] { 1, 2, 3, 3, 4 }));
        });
    }

    /// <summary>
    /// A query with unions of its own is added as a whole.
    /// </summary>
    [Test]
    public void Unions_Inside_Of_The_Other_Query()
    {
        Assert.Multiple(() =>
        {
            Assert.That(this.Read(this.Ids(1, 2).UnionAll(this.Ids(2, 3).Union(this.Ids(3, 4)))), Is.EqualTo(new[] { 1, 2, 2, 3, 4 }));
            Assert.That(this.Read(this.Ids(1, 2).UnionAll(this.Ids(2, 3).Union(this.Ids(3, 4)).OrderByDescending(x => x.ID))), Is.EqualTo(new[] { 1, 2, 2, 3, 4 }));
            Assert.That(this.Read(this.Ids(1, 2).Union(this.Ids(2, 3).UnionAll(this.Ids(3, 4)))), Is.EqualTo(new[] { 1, 2, 3, 4 }));
            Assert.That(this.Read(this.Ids(1, 2).UnionAll(this.Ids(2, 3).UnionAll(this.Ids(3, 4)))), Is.EqualTo(new[] { 1, 2, 2, 3, 3, 4 }));
            Assert.That(
                this.Read(this.Ids(1, 2).UnionAll(this.Ids(2, 3).UnionAll(this.Ids(3, 4).Union(this.Ids(4, 5))))),
                Is.EqualTo(new[] { 1, 2, 2, 3, 3, 4, 5 }));
            Assert.That(
                this.Read(this.Ids(1, 2).Union(this.Ids(2, 5).Union(this.Ids(6, 7)).OrderByDescending(x => x.ID).Take(3))),
                Is.EqualTo(new[] { 1, 2, 5, 6, 7 }));
        });
    }

    [Test]
    public async Task Order_Paging_And_Count_Of_A_Union()
    {
        var union = this.Ids(1, 3).Union(this.Ids(2, 5)).OrderByDescending(x => x.ID);

        Assert.That(await Same(this.Db.Column<int>(union), this.Db.ColumnAsync<int>(union)), Is.EqualTo(new[] { 5, 4, 3, 2, 1 }));
        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Column<int>(union.Clone().Limit(1, 2)), Is.EqualTo(new[] { 4, 3 }));
            Assert.That(this.Db.Column<int>(union.Clone().Limit(1, 2).ToInlineSql()), Is.EqualTo(new[] { 4, 3 }));
            Assert.That(this.Db.RowCount(union), Is.EqualTo(5));
            Assert.That(this.Db.RowCount(union.Clone().Take(3)), Is.EqualTo(3));
            Assert.That(this.Db.Exists(union), Is.True);
            Assert.That(this.Db.Exists(this.Ids(98, 99).Union(this.Ids(98, 99))), Is.False);
        });
    }

    [Test]
    public void A_Union_As_A_List()
    {
        var union = this.Ids(1, 2).Union(this.Ids(2, 3));
        var sorted = union.Clone().OrderByDescending(x => x.ID);
        var page = sorted.Clone().Take(2);

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Count<User>(x => Sql.In(x.ID, union)), Is.EqualTo(3));
            Assert.That(this.Db.Count<User>(x => Sql.In(x.ID, sorted)), Is.EqualTo(3));
            Assert.That(this.Db.Column<int>(this.Db.From<User>().Where(x => Sql.In(x.ID, page)).OrderBy(x => x.ID).Select(x => x.ID)), Is.EqualTo(new[] { 2, 3 }));
        });
    }

    /// <summary>
    /// Whole rows with every type are compared, and sorted by a date.
    /// </summary>
    [Test]
    public void A_Union_Of_Entities()
    {
        var union = this.Db.From<User>().Where(x => x.ID <= 3).Union(this.Db.From<User>().Where(x => x.ID >= 2 && x.ID <= 5));
        var pairs = Pairs(1, 2).Union(Pairs(2, 3));

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Select<User>(union.Clone().OrderByDescending(x => x.Joined)).Select(x => x.ID), Is.EqualTo(new[] { 5, 4, 3, 2, 1 }));
            Assert.That(
                this.Db.Select<User>(union.Clone().OrderBy(x => x.ID)),
                Is.EqualTo(this.CreateUsers().Take(5)).UsingPropertiesComparer());
            Assert.That(this.Db.SelectMulti<User, User>(pairs).Select(x => (x.Item1.ID, x.Item2.ID)), Is.EquivalentTo(new[] { (1, 1), (2, 2), (3, 3) }));
        });

        Query<User> Pairs(int first, int last)
        {
            return this.Db.From<User>().Join<User>((x, y) => x.ID == y.ID, "y").Where(x => x.ID >= first && x.ID <= last);
        }
    }

    private Query<User> Ids(int first, int last)
    {
        return this.Db.From<User>().Where(x => x.ID >= first && x.ID <= last).Select(x => x.ID);
    }

    /// <summary>
    /// Reads the numbers with and without parameters. Without an order the database can give them in any one.
    /// </summary>
    private int[] Read(Query query)
    {
        int[] result = [.. this.Db.Column<int>(query).OrderBy(x => x)];
        Assert.That(this.Db.Column<int>(query.ToInlineSql()), Is.EquivalentTo(result));

        return result;
    }
}
