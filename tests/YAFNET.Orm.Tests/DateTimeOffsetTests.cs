// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

using YAF.Orm.Attributes;

namespace YAF.Orm.Tests;

/// <summary>
/// Columns with a DateTimeOffset. It is a point in time, so it is stored in UTC with both styles.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class DateTimeOffsetTests(TestDriver driver) : DatabaseTest(driver)
{
    private static readonly DateTimeOffset Noon = new(2026, 7, 2, 12, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// The same time as <see cref="Noon"/> in another place, where the next day has begun.
    /// </summary>
    private static readonly DateTimeOffset NoonElsewhere = Noon.ToOffset(TimeSpan.FromHours(13));

    private DatabaseConnection Open(DateStyle style)
    {
        var db = new Database(this.Driver.CreateDialect(new DialectOptions { DateStyle = style }), this.ConnectionString).Open();
        db.DropTable<Visit>();
        db.CreateTable<Visit>();

        return db;
    }

    [TearDown]
    public void DropTable()
    {
        using var db = new Database(this.Driver.CreateDialect(new DialectOptions()), this.ConnectionString).Open();
        db.DropTable<Visit>();
    }

    [TestCase(DateStyle.Utc)]
    [TestCase(DateStyle.AsGiven)]
    public async Task Every_Way_To_Write_Keeps_The_Point_In_Time(DateStyle style)
    {
        using var db = this.Open(style);
        db.Insert(NewVisit(1));
        db.InsertAll([NewVisit(2), NewVisit(3)]);
        db.BulkInsert([NewVisit(4)]);
        db.BulkCopy([NewVisit(5)]);
        await db.BulkCopyAsync([NewVisit(6)]);
        db.Insert(new Visit { ID = 7 });
        db.Update(NewVisit(7));
        db.Insert(new Visit { ID = 8 });
        db.UpdateOnly(() => new Visit { At = NoonElsewhere, End = NoonElsewhere, Zoned = NoonElsewhere }, x => x.ID == 8);

        var rows = db.Select<Visit>();
        var values = rows.SelectMany(x => new[] { x.At, x.End!.Value, x.Zoned!.Value }).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(rows, Has.Count.EqualTo(8));
            Assert.That(values, Has.All.EqualTo(Noon));
            Assert.That(values.Select(x => x.Offset), Has.All.EqualTo(TimeSpan.Zero));
        });
    }

    [TestCase(DateStyle.Utc)]
    [TestCase(DateStyle.AsGiven)]
    public void Null_And_Conditions(DateStyle style)
    {
        using var db = this.Open(style);
        db.Insert(new Visit { ID = 1, At = Noon.AddHours(1) });
        db.BulkCopy([new Visit { ID = 2, At = Noon, End = Noon, Zoned = Noon }]);
        DateTimeOffset[] list = [NoonElsewhere, Noon.AddDays(1)];
        DateTimeOffset? none = null;

        Assert.Multiple(() =>
        {
            Assert.That((db.SingleById<Visit>(1)!.End, db.SingleById<Visit>(1)!.Zoned), Is.EqualTo((none, none)));
            Assert.That(Ids(x => x.At == NoonElsewhere), Is.EqualTo(new[] { 2 }));
            Assert.That(Ids(x => x.At > NoonElsewhere), Is.EqualTo(new[] { 1 }));
            Assert.That(Ids(x => x.At <= NoonElsewhere), Is.EqualTo(new[] { 2 }));
            Assert.That(Ids(x => list.Contains(x.At)), Is.EqualTo(new[] { 2 }));
            Assert.That(Ids(x => x.Zoned == NoonElsewhere), Is.EqualTo(new[] { 2 }));
            Assert.That(Ids(x => x.Zoned < NoonElsewhere.AddMinutes(1)), Is.EqualTo(new[] { 2 }));
            Assert.That(Ids(x => x.End == null), Is.EqualTo(new[] { 1 }));
            Assert.That(Ids(x => x.End == none), Is.EqualTo(new[] { 1 }));
            Assert.That(Ids(x => x.End == x.At), Is.EqualTo(new[] { 2 }));
            Assert.That(Ids(x => x.Zoned == x.At), Is.EqualTo(new[] { 2 }));
            Assert.That(db.Column<int>(db.From<Visit>().OrderBy(x => x.At).Select(x => x.ID)), Is.EqualTo(new[] { 2, 1 }));
            Assert.That(db.Scalar<DateTimeOffset>(db.From<Visit>().Select(x => Sql.Max(x.At))), Is.EqualTo(Noon.AddHours(1)));
        });

        int[] Ids(System.Linq.Expressions.Expression<Func<Visit, bool>> where) =>
            [.. db.Select(where).Select(x => x.ID).OrderBy(x => x)];
    }

    [Test]
    public void The_Default_Is_In_Utc_And_The_Schema_Is_As_Expected()
    {
        using var db = this.Open(DateStyle.Utc);
        var table = db.Dialect.QuoteName("Visit");
        db.Execute($"INSERT INTO {table} ({db.Dialect.QuoteName("ID")}, {db.Dialect.QuoteName("At")}) VALUES (1, @at)", new { at = Noon });

        Assert.Multiple(() =>
        {
            Assert.That(db.Single<Visit>()!.Since, Is.EqualTo(Noon));
            Assert.That(db.GetSchemaDiff<Visit>(), Is.Empty);
        });
    }

    private static Visit NewVisit(int id) => new() { ID = id, At = NoonElsewhere, End = NoonElsewhere, Zoned = NoonElsewhere };

    /// <summary>
    /// A table with the usual type of the columns and one with a time zone.
    /// </summary>
    public class Visit
    {
        public int ID { get; set; }

        public DateTimeOffset At { get; set; } = Noon;

        public DateTimeOffset? End { get; set; }

        [ColumnType(DatabaseKind.SqlServer, "DATETIMEOFFSET(7)")]
        [ColumnType(DatabaseKind.PostgreSql, "TIMESTAMP WITH TIME ZONE")]
        public DateTimeOffset? Zoned { get; set; }

        [Default("2026-07-03T01:00:00+13:00")]
        public DateTimeOffset Since { get; set; } = Noon;
    }
}
