// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq;

using NUnit.Framework;

using YAF.Orm.Attributes;

namespace YAF.Orm.Tests;

/// <summary>
/// The types for dates that only PostgreSQL has. The session is not in UTC.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.PostgreSqlFixtures))]
public class PostgreSqlDateTests(TestDriver driver) : DatabaseTest(driver)
{
    private static readonly DateTime Noon = new(2026, 1, 2, 12, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public void CreateTable()
    {
        this.Db.Execute("SET TIME ZONE 'America/New_York'");
        this.Db.DropTable<Event>();
        this.Db.CreateTable<Event>();
    }

    [Test]
    public void A_Date_Without_A_Time_Is_Read()
    {
        this.Db.Insert(new Event { ID = 1, Day = Noon, At = Noon });
        this.Db.Insert(new Event { ID = 2, At = Noon });

        Assert.Multiple(() =>
        {
            Assert.That(this.Db.SingleById<Event>(1)!.Day, Is.EqualTo(Noon.Date));
            Assert.That(this.Db.SingleById<Event>(1)!.Day!.Value.Kind, Is.EqualTo(DateTimeKind.Utc));
            Assert.That(this.Db.SingleById<Event>(2)!.Day, Is.Null);
            Assert.That(this.Db.Scalar<DateTime>("SELECT DATE '2026-01-02'"), Is.EqualTo(Noon.Date));
            Assert.That(this.Db.Scalar<DateTimeOffset>("SELECT DATE '2026-01-02'"), Is.EqualTo(new DateTimeOffset(Noon.Date)));
            Assert.That(this.Db.Scalar<TimeSpan>("SELECT TIME '10:30'"), Is.EqualTo(new TimeSpan(10, 30, 0)));
#if !NET481
            Assert.That(this.Db.Scalar<object>("SELECT TIME '10:30'"), Is.EqualTo(new TimeOnly(10, 30)));
            Assert.That(this.Db.Scalar<object>("SELECT DATE '2026-01-02'"), Is.EqualTo(new DateOnly(2026, 1, 2)));
#endif
        });
    }

    [Test]
    public void A_Date_With_A_Time_Zone_Is_Not_Moved()
    {
        this.Db.Insert(new Event { ID = 1, At = Noon, Plain = Noon });
        this.Db.InsertAll([new Event { ID = 2, At = Noon.AddHours(1) }, new Event { ID = 3, At = Noon.AddHours(2) }]);
        this.Db.BulkInsert([new Event { ID = 4, At = Noon.AddHours(3) }]);
        this.Db.Update(this.Db.SingleById<Event>(1)!);
        this.Db.UpdateOnly(() => new Event { At = Noon.AddHours(1) }, x => x.ID == 2);
        this.Db.UpdateOnly(() => new Event { At = Noon, Maybe = Noon }, x => x.ID == 3);
        this.Db.Execute("UPDATE \"yaf_Event\" SET \"Maybe\" = NULL WHERE \"ID\" <> 3");

        var hours = this.Db.Column<int>("SELECT CAST(EXTRACT(HOUR FROM \"At\" AT TIME ZONE 'UTC') AS INTEGER) FROM \"yaf_Event\" ORDER BY \"ID\"");
        var first = this.Db.SingleById<Event>(1)!;

        Assert.Multiple(() =>
        {
            Assert.That(hours, Is.EqualTo(new[] { 12, 13, 12, 15 }));
            Assert.That((first.At, first.Plain), Is.EqualTo((Noon, Noon)));
        });
    }

    [Test]
    public void Conditions_With_A_Time_Zone()
    {
        this.Db.InsertAll([
            new Event { ID = 1, At = Noon, Maybe = Noon, Plain = Noon }, new Event { ID = 2, At = Noon.AddHours(1), Plain = Noon }]);
        DateTime[] dates = [Noon, Noon.AddHours(9)];

        Assert.Multiple(() =>
        {
            Assert.That(this.Find(x => x.At == Noon), Is.EqualTo(new[] { 1 }));
            Assert.That(this.Find(x => Noon == x.At), Is.EqualTo(new[] { 1 }));
            Assert.That(this.Find(x => x.At > Noon), Is.EqualTo(new[] { 2 }));
            Assert.That(this.Find(x => Noon.AddMinutes(1) > x.At), Is.EqualTo(new[] { 1 }));
            Assert.That(this.Find(x => dates.Contains(x.At)), Is.EqualTo(new[] { 1 }));
            Assert.That(this.Find(x => x.At == x.Plain), Is.EqualTo(new[] { 1 }));
            Assert.That(this.Find(x => x.At > x.Plain), Is.EqualTo(new[] { 2 }));
            Assert.That(this.Find(x => x.At == x.Maybe), Is.EqualTo(new[] { 1 }));
            Assert.That(this.Find(x => (x.Maybe ?? Noon.AddHours(1)) == Noon.AddHours(1)), Is.EqualTo(new[] { 2 }));
            Assert.That(this.Find(x => x.Maybe.GetValueOrDefault() < Noon), Is.EqualTo(new[] { 2 }));
            Assert.That(this.Db.Column<int>(this.Db.From<Event>().GroupBy(x => x.ID).Having(x => Sql.Max(x.At) > Noon).Select(x => x.ID)), Is.EqualTo(new[] { 2 }));
            Assert.That(this.Db.Scalar<Event, DateTime>(x => Sql.Max(x.At)), Is.EqualTo(Noon.AddHours(1)));
        });
    }

    /// <summary>
    /// Finds the rows, once with parameters and once with the values in the text.
    /// </summary>
    private int[] Find(System.Linq.Expressions.Expression<Func<Event, bool>> condition)
    {
        var query = this.Db.From<Event>().Where(condition).OrderBy(x => x.ID).Select(x => x.ID);
        var result = this.Db.Column<int>(query).ToArray();
        Assert.That(this.Db.Column<int>(query.ToInlineSql()), Is.EqualTo(result));

        return result;
    }

    private class Event
    {
        [PrimaryKey]
        public int ID { get; set; }

        [ColumnType(DatabaseKind.PostgreSql, "DATE")]
        public DateTime? Day { get; set; }

        [ColumnType(DatabaseKind.PostgreSql, "TIMESTAMPTZ")]
        public DateTime At { get; set; }

        [ColumnType(DatabaseKind.PostgreSql, "timestamp(3) with time zone")]
        public DateTime? Maybe { get; set; }

        public DateTime Plain { get; set; }
    }
}
