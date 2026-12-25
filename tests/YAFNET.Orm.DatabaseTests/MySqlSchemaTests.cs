// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using NUnit.Framework;

using YAF.Orm.Attributes;

namespace YAF.Orm.Tests;

/// <summary>
/// MODIFY removes every part of a column that it does not repeat.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.MySqlFixtures))]
public class MySqlSchemaTests(TestDriver driver) : SchemaTest(driver)
{
    [Test]
    public void The_Values_Of_An_Enum_Keep_Their_Case()
    {
        this.Db.CreateTable<Shirt>();
        this.Db.Execute("INSERT INTO yaf_Shirt VALUES (1, 'small')");
        Assert.That(this.Db.Single<Shirt>()!.Size, Is.EqualTo("small"));
        Assert.That(this.Diff(typeof(Shirt)), Is.Empty);

        this.Db.AlterColumn<RequiredShirt>(x => x.Size);
        Assert.That(this.Db.Single<Shirt>()!.Size, Is.EqualTo("small"));
        Assert.That(this.Db.Scalar<string>("SELECT COLUMN_TYPE FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND COLUMN_NAME = 'Size'"), Is.EqualTo("enum('small','Large','it''s')"));
    }

    private class Shirt
    {
        [PrimaryKey]
        public int ID { get; set; }

        [ColumnType(DatabaseKind.MySql, "enum('small','Large','it''s')")]
        public string? Size { get; set; }
    }

    [Alias("Shirt")]
    private class RequiredShirt
    {
        [PrimaryKey]
        public int ID { get; set; }

        [Required]
        [ColumnType(DatabaseKind.MySql, "enum('small','Large','it''s')")]
        public string Size { get; set; } = string.Empty;
    }
}
