// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Threading.Tasks;

using NUnit.Framework;

using YAF.Orm.Attributes;

namespace YAF.Orm.Tests;

/// <summary>
/// A bulk copy into columns with other types, names and defaults.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.Fixtures))]
public class BulkCopyTypeTests(TestDriver driver) : SchemaTest(driver)
{
    [Test]
    public async Task All_Types()
    {
        this.Db.CreateTable<CopyItem>();
        CopyItem[] items =
        [
            new()
            {
                Short = -5, Byte = 200, Float = 1.5f, Span = TimeSpan.FromMinutes(61),
                Name = "a", Small = 7, Real = 0.25, Share = -0.126, Number = 12,
                Zone = SampleData.Start.AddTicks(12345), Day = new DateTime(2026, 5, 6, 0, 0, 0, DateTimeKind.Utc), WithDefault = 1, Odd = "b"
            },
            new() { Zone = SampleData.Start, Day = SampleData.Start.Date }
        ];

        this.Db.BulkInsert(items);
        Assert.That(this.Db.BulkCopy(items), Is.EqualTo(2));
        Assert.That(await this.Db.BulkCopyAsync(items), Is.EqualTo(2));

        var rows = this.Db.Select(this.Db.From<CopyItem>().OrderBy(x => x.ID));
        rows.ForEach(x => x.ID = 0);

        Assert.Multiple(() =>
        {
            Assert.That(rows, Has.Count.EqualTo(6));
            Assert.That(rows.GetRange(2, 2), Is.EqualTo(rows.GetRange(0, 2)).UsingPropertiesComparer());
            Assert.That(rows.GetRange(4, 2), Is.EqualTo(rows.GetRange(0, 2)).UsingPropertiesComparer());
            Assert.That(rows[3].WithDefault, Is.Null, "NULL and not the default");
            Assert.That(rows[2].Odd, Is.EqualTo("b"));
            Assert.That(rows[2].Zone, Is.EqualTo(rows[0].Zone));
        });
    }

    [Test]
    public void Without_A_Column_To_Write()
    {
        this.Db.CreateTable<OnlyKey>();
        Assert.That(this.Db.BulkCopy([new OnlyKey(), new OnlyKey()]), Is.EqualTo(2));
        Assert.That(this.Db.Count<OnlyKey>(), Is.EqualTo(2));
    }

    public class OnlyKey
    {
        [AutoIncrement]
        public int ID { get; set; }
    }

    public class CopyItem
    {
        [AutoIncrement]
        public int ID { get; set; }

        public short Short { get; set; }

        public byte Byte { get; set; }

        public float Float { get; set; }

        public TimeSpan Span { get; set; }

        [Default("none")]
        public string? Name { get; set; }

        [ColumnType(DatabaseKind.SqlServer, "SMALLINT")]
        [ColumnType(DatabaseKind.PostgreSql, "SMALLINT")]
        [ColumnType(DatabaseKind.MySql, "SMALLINT")]
        public int Small { get; set; }

        [ColumnType(DatabaseKind.SqlServer, "REAL")]
        [ColumnType(DatabaseKind.PostgreSql, "REAL")]
        [ColumnType(DatabaseKind.MySql, "FLOAT")]
        public double Real { get; set; }

        [ColumnType(DatabaseKind.SqlServer, "DECIMAL(10, 2)")]
        [ColumnType(DatabaseKind.PostgreSql, "NUMERIC(10, 2)")]
        [ColumnType(DatabaseKind.MySql, "DECIMAL(10, 2)")]
        public int Number { get; set; }

        [ColumnType(DatabaseKind.SqlServer, "DECIMAL(10, 2)")]
        [ColumnType(DatabaseKind.PostgreSql, "NUMERIC(10, 2)")]
        [ColumnType(DatabaseKind.MySql, "DECIMAL(10, 2)")]
        public double Share { get; set; }

        [ColumnType(DatabaseKind.SqlServer, "DATETIME2")]
        [ColumnType(DatabaseKind.PostgreSql, "TIMESTAMPTZ")]
        [ColumnType(DatabaseKind.MySql, "DATETIME(6)")]
        public DateTime Zone { get; set; }

        [ColumnType(DatabaseKind.SqlServer, "DATE")]
        [ColumnType(DatabaseKind.PostgreSql, "DATE")]
        [ColumnType(DatabaseKind.MySql, "DATE")]
        public DateTime Day { get; set; }

        [Default(5)]
        public int? WithDefault { get; set; }

        [Alias("it's [an] odd \"name\"")]
        public string? Odd { get; set; }
    }
}
