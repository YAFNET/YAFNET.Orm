// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;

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
        });
    }

    private class Event
    {
        [PrimaryKey]
        public int ID { get; set; }

        [ColumnType(DatabaseKind.PostgreSql, "DATE")]
        public DateTime? Day { get; set; }

        public DateTime At { get; set; }
    }
}
