// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

namespace YAF.Orm.Tests;

/// <summary>
/// NULL in the rows, and the mapping of columns to properties.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class MappingTests(TestDriver driver) : DatabaseTest(driver)
{
    [Test]
    public void Null_Is_The_Default_Value()
    {
        this.AddRowWithNulls();
        var row = this.Db.Single<Attachment>();
        const string Nulls = "SELECT NULL AS ID, NULL AS Joined, NULL AS ProviderKey, NULL AS IsActive, NULL AS Level, NULL AS Name, NULL AS Points";

        Assert.Multiple(() =>
        {
            Assert.That(row, Is.EqualTo(new Attachment { ID = 1 }).UsingPropertiesComparer());
            Assert.That(this.Db.Single<User>(Nulls)!.Joined, Is.EqualTo(default(DateTime)));
            Assert.That(this.Db.Single<User>(Nulls)!.Name, Is.Null);
            Assert.That(this.Db.Single<(int, bool, Guid, string?, Level)>("SELECT NULL, NULL, NULL, NULL, NULL"), Is.EqualTo((0, false, Guid.Empty, (string?)null, Level.New)));
        });
    }

    /// <summary>
    /// NULL is read as the default value in every method, synchronous and asynchronous.
    /// </summary>
    [Test]
    public async Task Null_In_Every_Method()
    {
        this.AddRowWithNulls();
        this.Db.Insert(new Duel { UserID = 1 });
        var sql = this.Quote("SELECT 1 AS ID, NULL AS Bytes FROM yaf_Attachment");
        var query = this.Db.From<Attachment>().Select(x => new { x.ID, x.Bytes });
        var join = this.Db.From<Duel>().LeftJoin<Attachment>((d, a) => a.ID == d.OpponentID);

        Assert.That((await Same(this.Db.Select<Attachment>(), this.Db.SelectAsync<Attachment>())).Single().Bytes, Is.Zero);
        Assert.That((await Same(this.Db.Select<Attachment>(sql), this.Db.SelectAsync<Attachment>(sql))).Single().Bytes, Is.Zero);
        Assert.That(await Same(this.Db.Select<(int, long)>(query), this.Db.SelectAsync<(int, long)>(query)), Is.EqualTo(new[] { (1, 0L) }));
        Assert.That((await Same(this.Db.Single(query), this.Db.SingleAsync(query)))!.Bytes, Is.Zero);
        Assert.That((await Same(this.Db.SingleById<Attachment>(1), this.Db.SingleByIdAsync<Attachment>(1)))!.Bytes, Is.Zero);
        Assert.That((await Same(this.Db.SelectByIds<Attachment>(new[] { 1 }), this.Db.SelectByIdsAsync<Attachment>(new[] { 1 }))).Single().Bytes, Is.Zero);
        Assert.That((await Same(this.Db.LoadSelect<Duel>(), this.Db.LoadSelectAsync<Duel>())).Single().OpponentID, Is.Null);
        Assert.That((await Same(this.Db.LoadSingleById<Duel>(1), this.Db.LoadSingleByIdAsync<Duel>(1)))!.Opponent, Is.Null);
        Assert.That((await Same(this.Db.SelectMulti<Duel, Attachment>(join), this.Db.SelectMultiAsync<Duel, Attachment>(join))).Single().Item2.Bytes, Is.Zero);
        Assert.That(await Same(this.Db.Column<long>("SELECT NULL"), this.Db.ColumnAsync<long>("SELECT NULL")), Is.EqualTo(new[] { 0L }));
        Assert.That(await Same(this.Db.ColumnDistinct<long>("SELECT NULL"), this.Db.ColumnDistinctAsync<long>("SELECT NULL")), Is.EqualTo(new[] { 0L }));
        Assert.That((await Same(this.Db.Dictionary<int, long>(query), this.Db.DictionaryAsync<int, long>(query)))[1], Is.Zero);
        Assert.That(this.Db.Lookup<int, long>(query)[1], Is.EqualTo(new[] { 0L }));
        Assert.That((await this.Db.LookupAsync<int, long>(query))[1], Is.EqualTo(new[] { 0L }));
        Assert.That(await Same(this.Db.Scalar<bool>("SELECT NULL"), this.Db.ScalarAsync<bool>("SELECT NULL")), Is.False);
        Assert.That(await Same(this.Db.Scalar<Attachment, long>(x => x.Bytes), this.Db.ScalarAsync<Attachment, long>(x => x.Bytes)), Is.Zero);
    }

    [Test]
    public void Mapping_By_Name()
    {
        this.Db.Insert(NewUser("a"));

        Assert.Multiple(() =>
        {
            // the name of the column comes before the one of the property
            Assert.That(this.Db.Single<User>("SELECT 1 AS ID, 2 AS UserID")!.ID, Is.EqualTo(2));
            Assert.That(this.Db.Single<User>("SELECT 1 AS ID, 'x' AS Unknown")!.ID, Is.EqualTo(1));
            Assert.That(this.Db.Single<User>("SELECT 1 AS UserID, 2 AS UserID")!.ID, Is.EqualTo(1));
            Assert.That(this.Db.Single<User>("SELECT 1 AS UserID, 'x' AS Display")!.Display, Is.Empty, "Ignore");
            Assert.That(() => this.Db.Single<User>("SELECT 1 AS a, 2 AS b"), Throws.InvalidOperationException.With.Message.Contains("a, b"));
            Assert.That(() => this.Db.Select<IHaveId>("SELECT 1 AS ID"), Throws.InvalidOperationException);
            Assert.That(() => this.Db.Select<ReadingTests.TopicRow>("SELECT '1.0' AS Version"), Throws.InvalidOperationException.With.Message.Contains("Version"));
        });
    }

    [Test]
    public void The_Text_Null_Is_Not_Null()
    {
        this.Db.InsertAll([new User { Name = "null", Email = "null", Joined = Start }, NewUser("b")]);
        var name = "null";

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.Select<User>(x => x.Email == name).Select(x => x.ID), Is.EqualTo(new[] { 1 }));
            Assert.That(this.Db.Where<User>(new { Email = "null" }).Select(x => x.ID), Is.EqualTo(new[] { 1 }));
            Assert.That(this.Db.Select<User>(this.Quote("SELECT * FROM yaf_User WHERE Email = @name"), new { name }).Single().Email, Is.EqualTo("null"));
            Assert.That(this.Db.Execute(this.Quote("UPDATE yaf_User SET Email = NULL WHERE Email = @value"), new { value = DBNull.Value }), Is.Zero);
        });
    }

    /// <summary>
    /// Every column has NULL, also those whose property can't be null.
    /// </summary>
    private void AddRowWithNulls()
    {
        this.Db.Insert(new Attachment());
        this.Db.Execute(this.Quote("UPDATE yaf_Attachment SET Bytes = NULL, Small = NULL"));
    }
}
