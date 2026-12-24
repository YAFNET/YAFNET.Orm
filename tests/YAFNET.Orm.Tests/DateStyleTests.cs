// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Linq;

using NUnit.Framework;

namespace YAF.Orm.Tests;

/// <summary>
/// Dates that are stored as they are, and columns with a TimeSpan.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class DateStyleTests(TestDriver driver) : DatabaseTest(driver)
{
    private static readonly DateTime Date = new(2026, 7, 2, 0, 30, 0, DateTimeKind.Unspecified);

    private DatabaseConnection local = null!;

    [SetUp]
    public void OpenWithLocalDates()
    {
        this.local = new Database(this.Driver.CreateDialect(new DialectOptions { DateStyle = DateStyle.AsGiven }), this.ConnectionString).Open();
        this.local.CreateTableIfNotExists<Shift>();
    }

    [TearDown]
    public void CloseLocalDates()
    {
        this.local.DropTable<Shift>();
        this.local.Dispose();
    }

    [Test]
    public void Dates_Of_Every_Kind_Are_Not_Changed()
    {
        DateTimeKind[] kinds = [DateTimeKind.Local, DateTimeKind.Utc, DateTimeKind.Unspecified];
        this.local.InsertAll(kinds.Select(kind => new Shift { Day = DateTime.SpecifyKind(Date, kind) }));
        this.local.BulkInsert([.. kinds.Select(kind => new Shift { Day = DateTime.SpecifyKind(Date, kind) })]);
        var given = DateTime.SpecifyKind(Date, DateTimeKind.Local);
        this.local.UpdateOnly(() => new Shift { End = given }, x => x.Day == given);

        var rows = this.local.Select<Shift>();

        Assert.Multiple(() =>
        {
            Assert.That(rows, Has.Count.EqualTo(6));
            Assert.That(rows.Select(x => x.Day), Has.All.EqualTo(Date));
            Assert.That(rows.Select(x => x.End), Has.All.EqualTo(Date));
            Assert.That(rows.Select(x => x.Day.Kind).Concat(rows.Select(x => x.End!.Value.Kind)), Has.All.EqualTo(DateTimeKind.Unspecified));
        });
    }

    [Test]
    public void A_TimeSpan_Is_Written_Read_And_Compared()
    {
        this.local.Insert(new Shift { Day = Date, Start = TimeSpan.FromHours(6), Pause = null });
        this.local.Insert(new Shift { Day = Date, Start = new TimeSpan(1, 2, 3, 4, 5), Pause = TimeSpan.FromMinutes(-15) });
        var limit = TimeSpan.FromHours(6);
        TimeSpan[] list = [limit];

        var rows = this.local.Select(this.local.From<Shift>().OrderBy(x => x.ID));

        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(x => x.Start), Is.EqualTo(new[] { limit, new TimeSpan(1, 2, 3, 4, 5) }));
            Assert.That(rows.Select(x => x.Pause), Is.EqualTo(new TimeSpan?[] { null, TimeSpan.FromMinutes(-15) }));
            Assert.That(this.local.Count<Shift>(x => x.Start > limit), Is.EqualTo(1));
            Assert.That(this.local.Count<Shift>(x => list.Contains(x.Start)), Is.EqualTo(1));
            Assert.That(this.local.Count<Shift>(x => x.Pause == null), Is.EqualTo(1));
        });
    }

    /// <summary>
    /// A table with local dates.
    /// </summary>
    public class Shift
    {
        [Attributes.AutoIncrement]
        public int ID { get; set; }

        public DateTime Day { get; set; }

        public DateTime? End { get; set; }

        public TimeSpan Start { get; set; }

        public TimeSpan? Pause { get; set; }
    }
}
