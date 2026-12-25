// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System.Data.Common;

using NUnit.Framework;

using YAF.Orm.Attributes;

namespace YAF.Orm.Tests;

/// <summary>
/// MODIFY removes every part of a column that it does not repeat.
/// </summary>
[TestFixtureSource(typeof(Drivers), nameof(Drivers.MySqlFixtures))]
public class MySqlSchemaTests(TestDriver driver) : SchemaTest(driver)
{
    /// <summary>
    /// Only MariaDB has a CHECK that is a part of the column, in MySQL it always belongs to the table.
    /// </summary>
    [Test]
    public void The_Check_Of_A_Column_Stays()
    {
        this.Db.Execute(
            """
            CREATE TABLE yaf_Score (ID INT PRIMARY KEY, Points INT NOT NULL DEFAULT 1 COMMENT 'the `Points`' CHECK (Points >= 0 AND Points <> 13),
              Kind VARCHAR(20) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL CHECK (Kind <> '`Kind` it''s'))
            """);

        this.Db.AlterColumn<Score>(x => x.Points);
        this.Db.AlterColumn<Score>(x => x.Kind);

        Assert.That(this.Diff(typeof(Score)), Is.Empty);
        this.CheckScore("Points");
        Assert.That(this.Db.Scalar<string>("SELECT COLUMN_COMMENT FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND COLUMN_NAME = 'Points'"), Is.EqualTo("the `Points`"));
    }

    [Test]
    public void The_Check_Of_A_Renamed_Column_Stays()
    {
        Assume.That(this.Driver.Name, Is.EqualTo("MariaDb"), "MySQL renames no column with a CHECK");
        this.Db.Execute(
            """
            CREATE TABLE yaf_Score (ID INT PRIMARY KEY, Old INT NOT NULL COMMENT 'the `Old`' CHECK (Old >= 0 AND Old <> 13),
              OldKind VARCHAR(20) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL CHECK (OldKind <> '`Kind` it''s'))
            """);

        this.Db.AlterColumn<Score>(x => x.Points, "Old");
        this.Db.AlterColumn<Score>(x => x.Kind, "OldKind");

        this.CheckScore("Points");
        Assert.That(this.Db.Scalar<string>("SELECT COLUMN_COMMENT FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND COLUMN_NAME = 'Points'"), Is.EqualTo("the `Old`"));
    }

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

    private void CheckScore(string column)
    {
        this.Db.Execute($"INSERT INTO yaf_Score (ID, {column}, Kind) VALUES (1, 5, 'a')");
        Assert.That(() => this.Db.Execute($"UPDATE yaf_Score SET {column} = -1"), Throws.InstanceOf<DbException>());
        Assert.That(() => this.Db.Execute($"UPDATE yaf_Score SET {column} = 13"), Throws.InstanceOf<DbException>());
        Assert.That(() => this.Db.Execute("UPDATE yaf_Score SET Kind = '`Kind` it''s'"), Throws.InstanceOf<DbException>());
    }

    private class Score
    {
        [PrimaryKey]
        public int ID { get; set; }

        [Default(1)]
        public long Points { get; set; }

        [StringLength(50)]
        public string? Kind { get; set; }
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
